using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Web.Services;

// Es otra parte de CatalogoService: comparte sus comprobaciones de acceso y auditoría.
public partial class CatalogoService
{
    public async Task<bool> PuedeGestionarCampanas(ClaimsPrincipal actor,int establecimientoId)
    {
        await using var db=await factory.CreateDbContextAsync();
        return Gestiona(await RolEnCampo(db,actor,establecimientoId));
    }
    private static CampanaVista Vista(Campana c) => new(c.Id, c.PotreroId, c.Nombre, c.Cultivo,
        c.FechaInicio, c.FechaCierre, c.ResultadoCierre, c.ProduccionKg, c.MotivoCierre, c.Version);

    private static async Task<Potrero> AccesoPotrero(ApplicationDbContext db, ClaimsPrincipal actor,
        int id, bool editar = false)
    {
        var p = await db.Potreros.SingleOrDefaultAsync(p => p.Id == id)
            ?? throw new ReglaException("No se encontró el potrero.", 404);
        await AccesoEstablecimiento(db, actor, p.EstablecimientoId, editar);
        return p;
    }

    public async Task<PotreroVista> Potrero(ClaimsPrincipal actor, int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return Vista(await AccesoPotrero(db, actor, id));
    }

    public async Task<List<CampanaVista>> Campanas(ClaimsPrincipal actor, int potreroId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AccesoPotrero(db, actor, potreroId);
        var lista = await db.Campanas.AsNoTracking().Where(c => c.PotreroId == potreroId)
            .OrderByDescending(c => c.FechaInicio).ThenByDescending(c => c.Id).ToListAsync();
        return lista.Select(Vista).ToList();
    }

    private static async Task<int> ComprobarTerritorioActivo(ApplicationDbContext db, Potrero p)
    {
        var e = await db.Establecimientos.SingleAsync(e => e.Id == p.EstablecimientoId);
        if (!p.Activo || !e.Activo || !await db.Empresas.AnyAsync(x => x.Id == e.EmpresaId && x.Activa))
            throw new ReglaException("La empresa, el establecimiento y el potrero deben estar activos para modificar campañas.");
        return e.EmpresaId;
    }

    public async Task<int> GuardarCampana(ClaimsPrincipal actor, int potreroId, int? id, CampanaInput input)
    {
        Validar(input);
        if (string.IsNullOrWhiteSpace(input.Cultivo)) throw new ReglaException("Indicá el cultivo.");
        var motivo = id.HasValue ? Motivo(input.Motivo) : "Apertura explícita de campaña";
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var potrero = await AccesoPotrero(db, actor, potreroId);
        if (!Gestiona(await RolEnCampo(db,actor,potrero.EstablecimientoId))) throw new ReglaException("La gestión de campañas corresponde a administración o agronomía.",403);
        var empresaId = await ComprobarTerritorioActivo(db, potrero);
        var c = id.HasValue
            ? await db.Campanas.SingleOrDefaultAsync(c => c.Id == id && c.PotreroId == potreroId)
                ?? throw new ReglaException("No se encontró la campaña.", 404)
            : new Campana { PotreroId = potreroId };
        if (id.HasValue) {
            VersionActual(c.Version, input.Version);
            if (c.FechaCierre.HasValue) throw new ReglaException("La campaña está cerrada; su información se conserva para consulta.");
            var fechas = (await db.Eventos.Where(e=>e.CampanaId==c.Id).Select(e=>e.FechaOcurrencia).ToListAsync()).Select(f=>DateOnly.FromDateTime(f.Date));
            var jornadas = await db.Jornadas.Where(j=>j.TareaAgricola.CampanaId==c.Id).Select(j=>j.Fecha).ToListAsync();
            if (fechas.Concat(jornadas).Any(f=>f<input.FechaInicio)) throw new ReglaException("La apertura no puede dejar registros históricos fuera de la campaña.");
        }
        var normalizado = input.Nombre.Trim().ToUpperInvariant();
        if (await db.Campanas.AnyAsync(x => x.PotreroId == potreroId && x.NombreNormalizado == normalizado && x.Id != (id ?? 0)))
            throw new ReglaException("Ya existe una campaña con ese nombre en este potrero, incluso entre las cerradas.", 409);
        var antes = id.HasValue ? JsonSerializer.Serialize(Vista(c)) : null;
        c.Nombre = input.Nombre.Trim(); c.NombreNormalizado = normalizado;
        c.Cultivo = input.Cultivo.Trim(); c.FechaInicio = input.FechaInicio; c.Version = Guid.NewGuid();
        if (!id.HasValue) db.Campanas.Add(c);
        await db.SaveChangesAsync();
        await RegistrarCambio(db, actor, empresaId, "Campaña", c.Id, id.HasValue ? "Edición" : "Apertura", antes, Vista(c), motivo);
        await tx.CommitAsync();
        return c.Id;
    }

    public async Task CerrarCampana(ClaimsPrincipal actor, int potreroId, int id, CierreCampanaInput input)
    {
        Validar(input);
        var motivo = Motivo(input.Motivo);
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var potrero = await AccesoPotrero(db, actor, potreroId);
        if (!Gestiona(await RolEnCampo(db,actor,potrero.EstablecimientoId))) throw new ReglaException("La gestión de campañas corresponde a administración o agronomía.",403);
        var empresaId = await ComprobarTerritorioActivo(db, potrero);
        var c = await db.Campanas.SingleOrDefaultAsync(c => c.Id == id && c.PotreroId == potreroId)
            ?? throw new ReglaException("No se encontró la campaña.", 404);
        VersionActual(c.Version, input.Version);
        if (c.FechaCierre.HasValue) throw new ReglaException("La campaña ya está cerrada.", 409);
        if (input.FechaCierre < c.FechaInicio) throw new ReglaException("El cierre no puede ser anterior a la apertura.");
        if (await db.Tareas.AnyAsync(t=>t.CampanaId==id && t.Estado!="Finalizada" && t.Estado!="Cancelada")) throw new ReglaException("Finalizá o cancelá con motivo las tareas pendientes antes de cerrar la campaña.");
        var fechasEventos = (await db.Eventos.Where(e=>e.CampanaId==id).Select(e=>e.FechaOcurrencia).ToListAsync()).Select(f=>DateOnly.FromDateTime(f.Date));
        var fechasJornadas = await db.Jornadas.Where(j=>j.TareaAgricola.CampanaId==id).Select(j=>j.Fecha).ToListAsync();
        if (fechasEventos.Concat(fechasJornadas).Any(f=>f>input.FechaCierre)) throw new ReglaException("El cierre no puede ser anterior a los registros de la campaña.");
        var antes = JsonSerializer.Serialize(Vista(c));
        c.FechaCierre = input.FechaCierre; c.ResultadoCierre = input.Resultado;
        c.ProduccionKg = input.Resultado == "Pérdida" ? 0 : input.ProduccionKg;
        c.MotivoCierre = motivo; c.Version = Guid.NewGuid();
        await RegistrarCambio(db, actor, empresaId, "Campaña", id, "Cierre", antes, Vista(c), motivo);
        await tx.CommitAsync();
    }
}
