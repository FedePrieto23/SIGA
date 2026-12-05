using Siga.Api.Repositories;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Web.Services;

// Web y API llaman a este mismo servicio: las reglas se comprueban siempre en el servidor.
public partial class CatalogoService(IDbContextFactory<ApplicationDbContext> factory,
    IEmpresasRepository empresasRepository) : IEmpresasService
{
    private static string UsuarioId(ClaimsPrincipal actor) =>
        actor.Identity?.IsAuthenticated == true && actor.FindFirstValue(ClaimTypes.NameIdentifier) is string id
            ? id : throw new ReglaException("Iniciá sesión para continuar.", 401);

    private static async Task<PertenenciaEmpresa> AccesoEmpresa(ApplicationDbContext db, ClaimsPrincipal actor, int id, bool editar = false)
    {
        var usuarioId = UsuarioId(actor);
        var permiso = await db.PertenenciasEmpresa.SingleOrDefaultAsync(p => p.UsuarioId == usuarioId && p.EmpresaId == id && p.Activa);
        if (permiso is null) throw new ReglaException("No se encontró la empresa en tus accesos.", 404);
        if (editar && permiso.Rol != RolEmpresa.Administrador)
            throw new ReglaException("Tu acceso es de consulta. La modificación corresponde al administrador de la empresa.", 403);
        return permiso;
    }

    private static async Task<Establecimiento> AccesoEstablecimiento(ApplicationDbContext db, ClaimsPrincipal actor, int id, bool editar = false)
    {
        var e = await db.Establecimientos.SingleOrDefaultAsync(e => e.Id == id)
            ?? throw new ReglaException("No se encontró el establecimiento.", 404);
        var permiso = await AccesoEmpresa(db, actor, e.EmpresaId, editar);
        if (permiso.Rol != RolEmpresa.Administrador &&
            !await db.AsignacionesEstablecimiento.AnyAsync(a => a.UsuarioId == permiso.UsuarioId && a.EstablecimientoId == id))
            throw new ReglaException("No se encontró el establecimiento en tus accesos.", 404);
        return e;
    }

    private static void Validar(object input)
    {
        var errores = new List<ValidationResult>();
        if (!Validator.TryValidateObject(input, new ValidationContext(input), errores, true))
            throw new ReglaException(string.Join(" ", errores.Select(e => e.ErrorMessage)));
        if (input is EmpresaInput nombre && (nombre.Nombre ?? "").Trim().Length < 2)
            throw new ReglaException("El nombre debe tener al menos dos caracteres distintos de espacios.");
        if (input is EstablecimientoInput e && (string.IsNullOrWhiteSpace(e.Ubicacion) || string.IsNullOrWhiteSpace(e.Responsable)))
            throw new ReglaException("Ingresá la ubicación y el responsable.");
        if (input is PotreroInput p && string.IsNullOrWhiteSpace(p.ReferenciaLimites))
            throw new ReglaException("Indicá una referencia de los límites.");
    }

    private static void VersionActual(Guid actual, Guid recibida)
    {
        if (actual != recibida)
            throw new ReglaException("Otra persona modificó este registro. Volvé a cargarlo antes de guardar; tus cambios no se aplicaron.", 409);
    }

    private static string Motivo(string? motivo)
    {
        var valor = motivo?.Trim() ?? "";
        if (valor.Length < 5 || valor.Length > 300)
            throw new ReglaException("Explicá el motivo del cambio en entre 5 y 300 caracteres.");
        return valor;
    }

    private static EmpresaVista Vista(Empresa e, bool editar) => new(e.Id, e.Nombre, e.Activa, e.Version, editar);
    private static EstablecimientoVista Vista(Establecimiento e, bool editar) =>
        new(e.Id, e.EmpresaId, e.Nombre, e.Ubicacion, e.Responsable, e.SuperficieHectareas, e.Activo, e.Version, editar);
    private static PotreroVista Vista(Potrero p) => new(p.Id, p.EstablecimientoId, p.Nombre, p.SuperficieHectareas,
        p.ReferenciaLimites, p.Latitud, p.Longitud, p.Activo, p.Version,p.LimitesGeoJson);

    private static async Task RegistrarCambio(ApplicationDbContext db, ClaimsPrincipal actor, int empresaId,
        string entidad, int registroId, string accion, string? antes, object despues, string motivo)
    {
        db.CambiosAuditoria.Add(new CambioAuditoria {
            EmpresaId = empresaId, Entidad = entidad, RegistroId = registroId, Accion = accion,
            UsuarioId = UsuarioId(actor), Usuario = actor.Identity?.Name ?? "Usuario identificado",
            AntesJson = antes, DespuesJson = JsonSerializer.Serialize(despues), Motivo = motivo
        });
        await db.SaveChangesAsync();
    }

    public async Task<PerfilUsuario> Perfil(ClaimsPrincipal actor)
    {
        await using var db = await factory.CreateDbContextAsync();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == UsuarioId(actor))
            ?? throw new ReglaException("La cuenta no está disponible.", 401);
        return new(user.Email ?? "", user.AdministradorPlataforma);
    }

    public Task<List<EmpresaVista>> Empresas(ClaimsPrincipal actor) =>
        empresasRepository.ListarPorUsuario(UsuarioId(actor));

    public async Task<EmpresaVista> Empresa(ClaimsPrincipal actor, int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var permiso = await AccesoEmpresa(db, actor, id);
        var e = await db.Empresas.SingleAsync(e => e.Id == id);
        return Vista(e, permiso.Rol == RolEmpresa.Administrador);
    }

    public async Task<int> CrearEmpresa(ClaimsPrincipal actor, EmpresaInput input)
    {
        Validar(input);
        await using var db = await factory.CreateDbContextAsync();
        var userId = UsuarioId(actor);
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.AdministradorPlataforma))
            throw new ReglaException("Solo el administrador de plataforma puede crear empresas.", 403);
        await using var transaccion = await db.Database.BeginTransactionAsync();
        var e = new Empresa { Nombre = input.Nombre.Trim() };
        db.Empresas.Add(e);
        await db.SaveChangesAsync();
        db.PertenenciasEmpresa.Add(new() { UsuarioId = userId, EmpresaId = e.Id, Rol = RolEmpresa.Administrador });
        await RegistrarCambio(db, actor, e.Id, "Empresa", e.Id, "Alta", null, Vista(e, true), "Registro inicial");
        await transaccion.CommitAsync();
        return e.Id;
    }

    public async Task GuardarEmpresa(ClaimsPrincipal actor, int id, EmpresaInput input)
    {
        Validar(input);
        var motivo = Motivo(input.Motivo);
        await using var db = await factory.CreateDbContextAsync();
        await AccesoEmpresa(db, actor, id, true);
        await using var tx = await db.Database.BeginTransactionAsync();
        var e = await db.Empresas.SingleAsync(e => e.Id == id);
        VersionActual(e.Version, input.Version);
        if (!e.Activa) throw new ReglaException("Reactivá la empresa antes de editarla.");
        var antes = JsonSerializer.Serialize(Vista(e, true));
        e.Nombre = input.Nombre.Trim(); e.Version = Guid.NewGuid();
        await RegistrarCambio(db, actor, id, "Empresa", id, "Edición", antes, Vista(e, true), motivo);
        await tx.CommitAsync();
    }

    public async Task<List<EstablecimientoVista>> Establecimientos(ClaimsPrincipal actor, int empresaId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var permiso = await AccesoEmpresa(db, actor, empresaId);
        var consulta = db.Establecimientos.AsNoTracking().Where(e => e.EmpresaId == empresaId);
        if (permiso.Rol != RolEmpresa.Administrador)
            consulta = consulta.Where(e => db.AsignacionesEstablecimiento.Any(a => a.UsuarioId == permiso.UsuarioId && a.EstablecimientoId == e.Id));
        return await consulta.OrderBy(e => e.Nombre).Select(e => new EstablecimientoVista(e.Id, e.EmpresaId,
            e.Nombre, e.Ubicacion, e.Responsable, e.SuperficieHectareas, e.Activo, e.Version,
            permiso.Rol == RolEmpresa.Administrador)).ToListAsync();
    }

    public async Task<EstablecimientoVista> Establecimiento(ClaimsPrincipal actor, int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var e = await AccesoEstablecimiento(db, actor, id);
        var permiso = await AccesoEmpresa(db, actor, e.EmpresaId);
        return Vista(e, permiso.Rol == RolEmpresa.Administrador);
    }

    public async Task<FichaEstablecimientoVista> FichaEstablecimiento(ClaimsPrincipal actor, int id)
    {
        var establecimiento = await Establecimiento(actor, id);
        var empresa = await Empresa(actor, establecimiento.EmpresaId);
        var potreros = await Potreros(actor, id);
        return new(establecimiento, empresa, potreros);
    }

    public async Task<int> GuardarEstablecimiento(ClaimsPrincipal actor, int empresaId, int? id, EstablecimientoInput input)
    {
        Validar(input);
        var motivo = id.HasValue ? Motivo(input.Motivo) : "Registro inicial";
        await using var db = await factory.CreateDbContextAsync();
        await AccesoEmpresa(db, actor, empresaId, true);
        await using var tx = await db.Database.BeginTransactionAsync();
        if (!await db.Empresas.AnyAsync(e => e.Id == empresaId && e.Activa))
            throw new ReglaException("Reactivá la empresa antes de guardar establecimientos.");
        var e = id.HasValue
            ? await AccesoEstablecimiento(db, actor, id.Value, true)
            : new Establecimiento { EmpresaId = empresaId };
        if (e.EmpresaId != empresaId) throw new ReglaException("No se encontró el establecimiento.", 404);
        if (id.HasValue) { VersionActual(e.Version, input.Version); if (!e.Activo) throw new ReglaException("Reactivá el establecimiento antes de editarlo."); }
        var antes = id.HasValue ? JsonSerializer.Serialize(Vista(e, true)) : null;
        var nombre = input.Nombre.Trim();
        var normalizado = nombre.ToUpperInvariant();
        if (await db.Establecimientos.AnyAsync(x => x.EmpresaId == empresaId && x.NombreNormalizado == normalizado && x.Id != (id ?? 0)))
            throw new ReglaException("Ya hay un establecimiento con ese nombre, incluso entre los inactivos.", 409);
        e.Nombre = nombre; e.NombreNormalizado = normalizado;
        e.Ubicacion = input.Ubicacion.Trim(); e.Responsable = input.Responsable.Trim();
        e.SuperficieHectareas = input.SuperficieHectareas; e.Version = Guid.NewGuid();
        if (!id.HasValue) db.Establecimientos.Add(e);
        await db.SaveChangesAsync();
        await RegistrarCambio(db, actor, empresaId, "Establecimiento", e.Id,
            id.HasValue ? "Edición" : "Alta", antes, Vista(e, true), motivo);
        await tx.CommitAsync();
        return e.Id;
    }

    public async Task<List<PotreroVista>> Potreros(ClaimsPrincipal actor, int establecimientoId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AccesoEstablecimiento(db, actor, establecimientoId);
        return await db.Potreros.AsNoTracking().Where(p => p.EstablecimientoId == establecimientoId)
            .OrderBy(p => p.Nombre).Select(p => new PotreroVista(p.Id, p.EstablecimientoId, p.Nombre,
                p.SuperficieHectareas, p.ReferenciaLimites, p.Latitud, p.Longitud, p.Activo, p.Version,p.LimitesGeoJson)).ToListAsync();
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
            ? await db.Potreros.SingleOrDefaultAsync(p => p.Id == id && p.EstablecimientoId == establecimientoId)
                ?? throw new ReglaException("No se encontró el potrero.", 404)
            : new Potrero { EstablecimientoId = establecimientoId };
        if (id.HasValue) { VersionActual(p.Version, input.Version); if (!p.Activo) throw new ReglaException("Reactivá el potrero antes de editarlo."); }
        var antes = id.HasValue ? JsonSerializer.Serialize(Vista(p)) : null;
        var normalizado = input.Nombre.Trim().ToUpperInvariant();
        if (await db.Potreros.AnyAsync(x => x.EstablecimientoId == establecimientoId && x.NombreNormalizado == normalizado && x.Id != (id ?? 0)))
            throw new ReglaException("Ya hay un potrero con ese nombre, incluso entre los inactivos.", 409);
        p.Nombre = input.Nombre.Trim(); p.NombreNormalizado = normalizado;
        p.SuperficieHectareas = input.SuperficieHectareas;
        p.ReferenciaLimites = input.ReferenciaLimites.Trim();
        p.Latitud = input.Latitud; p.Longitud = input.Longitud; p.Version = Guid.NewGuid();
        if (!id.HasValue) db.Potreros.Add(p);
        await db.SaveChangesAsync();
        await RegistrarCambio(db, actor, establecimiento.EmpresaId, "Potrero", p.Id,
            id.HasValue ? "Edición" : "Alta", antes, Vista(p), motivo);
        await tx.CommitAsync();
        return p.Id;
    }

    public async Task CambiarEstado(ClaimsPrincipal actor, string entidad, int id, EstadoInput input)
    {
        var motivo = Motivo(input.Motivo);
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        int empresaId; bool activo; string antes; object despues;
        if (entidad == "Empresa")
        {
            await AccesoEmpresa(db, actor, id, true);
            var e = await db.Empresas.SingleAsync(e => e.Id == id);
            VersionActual(e.Version, input.Version); activo = !e.Activa;
            if (!activo && await db.Establecimientos.AnyAsync(x => x.EmpresaId == id && x.Activo))
                throw new ReglaException("Inactivá primero los establecimientos activos de esta empresa.");
            antes = JsonSerializer.Serialize(Vista(e, true));
            e.Activa = activo; e.Version = Guid.NewGuid(); empresaId = id; despues = Vista(e, true);
        }
        else if (entidad == "Establecimiento")
        {
            var e = await AccesoEstablecimiento(db, actor, id, true);
            VersionActual(e.Version, input.Version); activo = !e.Activo;
            if (!activo && await db.Potreros.AnyAsync(x => x.EstablecimientoId == id && x.Activo))
                throw new ReglaException("Inactivá primero los potreros activos de este establecimiento.");
            if (activo && !await db.Empresas.AnyAsync(x => x.Id == e.EmpresaId && x.Activa))
                throw new ReglaException("Reactivá primero la empresa.");
            antes = JsonSerializer.Serialize(Vista(e, true));
            e.Activo = activo; e.Version = Guid.NewGuid(); empresaId = e.EmpresaId; despues = Vista(e, true);
        }
        else if (entidad == "Potrero")
        {
            var p = await db.Potreros.SingleOrDefaultAsync(p => p.Id == id)
                ?? throw new ReglaException("No se encontró el potrero.", 404);
            var e = await AccesoEstablecimiento(db, actor, p.EstablecimientoId, true);
            VersionActual(p.Version, input.Version); activo = !p.Activo;
            if (!activo && await db.Campanas.AnyAsync(c => c.PotreroId == id && c.FechaCierre == null))
                throw new ReglaException("Cerrá primero las campañas abiertas de este potrero.");
            if (activo && (!e.Activo || !await db.Empresas.AnyAsync(x => x.Id == e.EmpresaId && x.Activa)))
                throw new ReglaException("Reactivá primero la empresa y el establecimiento.");
            antes = JsonSerializer.Serialize(Vista(p));
            p.Activo = activo; p.Version = Guid.NewGuid(); empresaId = e.EmpresaId; despues = Vista(p);
        }
        else throw new ReglaException("Tipo de registro inexistente.", 404);
        await RegistrarCambio(db, actor, empresaId, entidad, id, activo ? "Reactivación" : "Inactivación", antes, despues, motivo);
        await tx.CommitAsync();
    }

    public async Task<List<CambioAuditoria>> Historia(ClaimsPrincipal actor, int empresaId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await AccesoEmpresa(db, actor, empresaId, true);
        return await db.CambiosAuditoria.AsNoTracking().Where(c => c.EmpresaId == empresaId)
            .OrderByDescending(c => c.Id).Take(100).ToListAsync();
    }
}
