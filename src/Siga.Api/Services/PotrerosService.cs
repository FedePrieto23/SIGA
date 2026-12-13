using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Web.Services;

public partial class CatalogoService
{
    public async Task<FichaEstablecimientoVista> FichaEstablecimiento(ClaimsPrincipal actor, int id)
    {
        var establecimiento = await Establecimiento(actor, id);
        var empresa = await Empresa(actor, establecimiento.EmpresaId);
        var potreros = await Potreros(actor, id);

        return new(establecimiento, empresa, potreros);
    }

    public async Task<List<PotreroVista>> Potreros(ClaimsPrincipal actor, int establecimientoId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AccesoEstablecimiento(db, actor, establecimientoId);
        return await potrerosRepository.Listar(db, establecimientoId);
    }

    public async Task<int> GuardarPotrero(ClaimsPrincipal actor, int establecimientoId, int? id, PotreroInput input)
    {
        Validar(input);
        var motivo = id.HasValue ? Motivo(input.Motivo) : "Registro inicial";
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var establecimiento = await AccesoEstablecimiento(db, actor, establecimientoId, true);

        if (!establecimiento.Activo || !await db.Empresas.AnyAsync(e => e.Id == establecimiento.EmpresaId && e.Activa))
            throw new ReglaException("La empresa y el establecimiento deben estar activos para guardar potreros.");

        var p = id.HasValue
            ? await potrerosRepository.Buscar(db, id.Value, establecimientoId)
                ?? throw new ReglaException("No se encontró el potrero.", 404)
            : new Potrero { EstablecimientoId = establecimientoId };

        if (id.HasValue)
        {
            VersionActual(p.Version, input.Version);

            if (!p.Activo)
                throw new ReglaException("Reactivá el potrero antes de editarlo.");
        }

        var antes = id.HasValue ? JsonSerializer.Serialize(Vista(p)) : null;
        var normalizado = input.Nombre.Trim().ToUpperInvariant();

        if (await potrerosRepository.ExisteNombre(db, establecimientoId, normalizado, id))
            throw new ReglaException("Ya hay un potrero con ese nombre, incluso entre los inactivos.", 409);

        p.Nombre = input.Nombre.Trim();
        p.NombreNormalizado = normalizado;
        p.SuperficieHectareas = input.SuperficieHectareas;
        p.ReferenciaLimites = input.ReferenciaLimites.Trim();

        if (input.Latitud.HasValue && input.Longitud.HasValue)
        {
            p.Latitud = input.Latitud;
            p.Longitud = input.Longitud;
        }

        p.Version = Guid.NewGuid();

        if (!id.HasValue)
            potrerosRepository.Agregar(db, p);

        await db.SaveChangesAsync();
        await RegistrarCambio(db, actor, establecimiento.EmpresaId, "Potrero", p.Id,
            id.HasValue ? "Edición" : "Alta", antes, Vista(p), motivo);
        await tx.CommitAsync();
        return p.Id;
    }

    private async Task<Potrero> AccesoPotrero(ApplicationDbContext db, ClaimsPrincipal actor,
        int id, bool editar = false)
    {
        var p = await potrerosRepository.Buscar(db, id)
            ?? throw new ReglaException("No se encontró el potrero.", 404);
        await AccesoEstablecimiento(db, actor, p.EstablecimientoId, editar);
        return p;
    }

    public async Task<PotreroVista> Potrero(ClaimsPrincipal actor, int id)
    {
        await using var db = await factory.CreateDbContextAsync();

        return Vista(await AccesoPotrero(db, actor, id));
    }
}
