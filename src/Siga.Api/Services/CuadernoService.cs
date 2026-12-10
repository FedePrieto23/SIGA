using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Web.Services;

public partial class CatalogoService
{
    public async Task<object> OperacionRecibida(ClaimsPrincipal actor, Guid id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var o = await db.OperacionesCampo.FindAsync(UsuarioId(actor), id);
        return new
        {
            recibida = o is not null,
            id = o?.RegistroId,
            tipo = o?.Tipo
        };
    }

    private static bool Gestiona(RolEmpresa rol) => rol is RolEmpresa.Administrador or RolEmpresa.Agronomo;

    private static async Task<RolEmpresa> RolEnCampo(ApplicationDbContext db, ClaimsPrincipal actor, int establecimientoId)
    {
        var e = await AccesoEstablecimiento(db, actor, establecimientoId);
        return (await AccesoEmpresa(db, actor, e.EmpresaId)).Rol;
    }

    private async Task<(Campana c, Potrero p, RolEmpresa rol, int empresaId)> AccesoCampana(
        ApplicationDbContext db, ClaimsPrincipal actor, int id, bool gestionar = false, bool abierta = false)
    {
        var c = await db.Campanas.SingleOrDefaultAsync(c => c.Id == id)
            ?? throw new ReglaException("No se encontró la campaña.", 404);
        var p = await AccesoPotrero(db, actor, c.PotreroId);
        var rol = await RolEnCampo(db, actor, p.EstablecimientoId);

        if (gestionar && !Gestiona(rol))
            throw new ReglaException("Esta operación corresponde a administración o agronomía.", 403);
        var e = await db.Establecimientos.SingleAsync(e => e.Id == p.EstablecimientoId);

        if (abierta)
        {
            await ComprobarTerritorioActivo(db, p);
            if (c.FechaCierre.HasValue)
                throw new ReglaException("La campaña está cerrada. El pendiente se conserva para su revisión.", 409);
        }
        return (c, p, rol, e.EmpresaId);
    }

    private static async Task<int?> Reintento(ApplicationDbContext db, ClaimsPrincipal actor, Guid id, string tipo, object input)
    {
        if (id == Guid.Empty)
            throw new ReglaException("Falta el identificador estable de la operación.");
        var usuario = UsuarioId(actor);
        if (db.Database.IsNpgsql())
        {
            // Dos envíos simultáneos del mismo pendiente deben confirmar la misma operación.
            var clave = usuario + ":" + id;
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({clave}, 0))");
        }
        var o = await db.OperacionesCampo.FindAsync(usuario, id);

        if (o is null)
            return null;
        if (o.Tipo != tipo || o.Huella != Huella(input))
            throw new ReglaException("El identificador ya se usó con otros datos. Revisá el pendiente antes de crear uno nuevo.", 409);
        return o.RegistroId;
    }

    private static string Huella(object input) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(input))));

    private static void RegistrarOperacion(ApplicationDbContext db, ClaimsPrincipal actor, Guid id, string tipo, object input, int registroId) =>
        db.OperacionesCampo.Add(new()
        {
            UsuarioId = UsuarioId(actor),
            OperacionId = id,
            Tipo = tipo,
            Huella = Huella(input),
            RegistroId = registroId
        });

    private static void Texto(string? texto, string nombre, int minimo = 1)
    {
        if ((texto ?? "").Trim().Length < minimo)
            throw new ReglaException($"Completá {nombre}.");
    }

    private static void FechaEnCampana(DateOnly fecha, Campana c, DateTimeOffset? ahora = null)
    {
        if (!FechaOperativa.EnCampana(fecha, c.FechaInicio, ahora ?? DateTimeOffset.UtcNow))
            throw new ReglaException("La fecha debe estar entre la apertura de campaña y hoy.");
    }

    private static FotoVista Vista(Fotografia f) => new(f.Id, f.AutorCaptura, f.FechaCaptura, f.Latitud, f.Longitud,
        f.OrigenDatos, f.CargadaPor, f.FechaRecepcionUtc, f.HuellaSha256);

    private static EventoVista Vista(Evento e, List<FotoVista>? fotos = null) => new(e.Id, e.Tipo, e.Descripcion,
        e.FechaOcurrencia, e.FechaRecepcionUtc, e.Autor, e.Latitud, e.Longitud, e.Activo, e.Version, fotos ?? []);

    public async Task<CuadernoVista> Cuaderno(ClaimsPrincipal actor, int campanaId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var (c, p, rol, _) = await AccesoCampana(db, actor, campanaId);
        var e = await AccesoEstablecimiento(db, actor, p.EstablecimientoId);
        var gestion = Gestiona(rol);
        var uid = UsuarioId(actor);
        var tareas = await db.Tareas.AsNoTracking().Where(t => t.CampanaId == campanaId &&
            (rol != RolEmpresa.Contratista || t.AsignadoUsuarioId == uid)).OrderBy(t => t.FechaPrevista).ToListAsync();
        var ids = tareas.Select(t => t.Id).ToList();
        var jornadas = await db.Jornadas.AsNoTracking().Include(j => j.Recursos).Where(j => ids.Contains(j.TareaAgricolaId)).ToListAsync();
        var evaluaciones = await db.Evaluaciones.AsNoTracking().Where(v => ids.Contains(v.TareaAgricolaId)).ToListAsync();
        var origenes = tareas.Where(t => t.EventoId.HasValue).Select(t => t.EventoId!.Value).ToList();
        var eventos = await db.Eventos.AsNoTracking().Where(x => x.CampanaId == campanaId &&
            (rol != RolEmpresa.Contratista || origenes.Contains(x.Id))).ToListAsync();
        var eventoIds = eventos.Select(x => x.Id).ToList();
        var fotos = await db.Fotografias.AsNoTracking().Where(f => eventoIds.Contains(f.EventoId)).Select(f => new
        {
            f.EventoId,
            Vista = new FotoVista(f.Id, f.AutorCaptura, f.FechaCaptura, f.Latitud, f.Longitud, f.OrigenDatos, f.CargadaPor, f.FechaRecepcionUtc, f.HuellaSha256)
        }).ToListAsync();
        var vistas = tareas.Select(t => new TareaVista(t.Id, t.EventoId, t.Tipo, t.Descripcion, t.FechaPrevista,
            t.AsignadoUsuarioId, t.Responsable, t.Externa, t.Estado, t.Version,
            jornadas.Where(j => j.TareaAgricolaId == t.Id).OrderBy(j => j.Fecha).Select(j => new JornadaVista(j.Id, j.Fecha,
                j.Ejecutor, j.TrabajoRealizado, j.Autor, gestion ? j.CostoTrabajo : null, j.Moneda, j.Activa, j.Version,
                j.Recursos.Where(r => r.Vigente).Select(r => new RecursoVista(r.Clase, r.Nombre, r.Cantidad, r.Unidad, gestion ? r.CostoUnitario : null)).ToList(),
                gestion ? j.CostoTrabajo + j.Recursos.Where(r => r.Vigente).Sum(r => r.Cantidad * r.CostoUnitario) : null)).ToList(),
            evaluaciones.Where(v => v.TareaAgricolaId == t.Id).OrderBy(v => v.Fecha).Select(v => new EvaluacionVista(v.Id, v.Fecha,
                v.Resultado, v.Observaciones, v.Evaluador, v.Activa, v.Version,
                v.Fecha.DayNumber - (jornadas.Where(j => j.TareaAgricolaId == t.Id && j.Activa).Select(j => j.Fecha).DefaultIfEmpty(v.Fecha).Max()).DayNumber)).ToList())).ToList();
        var costos = gestion ? jornadas.Where(j => j.Activa).GroupBy(j => j.Moneda)
            .Select(g => new TotalMoneda(g.Key, g.Sum(j => j.CostoTrabajo + j.Recursos.Where(r => r.Vigente).Sum(r => r.Cantidad * r.CostoUnitario)))).ToList() : [];
        var usuarios = gestion ? await db.PertenenciasEmpresa.Where(m => m.EmpresaId == e.EmpresaId && m.Activa &&
            (m.Rol == RolEmpresa.Administrador || db.AsignacionesEstablecimiento.Any(a => a.UsuarioId == m.UsuarioId && a.EstablecimientoId == e.Id)))
            .Select(m => new UsuarioAsignable(m.UsuarioId, m.Usuario.Email ?? m.UsuarioId, m.Rol.ToString())).ToListAsync() : [];
        return new(Vista(c), Vista(p), Vista(e, gestion), rol.ToString(), gestion, rol != RolEmpresa.Contratista, gestion,
            eventos.OrderByDescending(x => x.FechaOcurrencia).Select(x => Vista(x, fotos.Where(f => f.EventoId == x.Id).Select(f => f.Vista).ToList())).ToList(), vistas, usuarios, costos);
    }

    public async Task<CapturaCampoVista> PrepararCaptura(ClaimsPrincipal actor, int campanaId, int? tareaAbiertaId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var (campana, potrero, rol, _) = await AccesoCampana(db, actor, campanaId, abierta: true);
        var establecimiento = await AccesoEstablecimiento(db, actor, potrero.EstablecimientoId);
        var usuario = UsuarioId(actor);
        var gestiona = Gestiona(rol);
        var tareas = await db.Tareas.AsNoTracking()
            .Where(t => t.CampanaId == campanaId && (t.Estado == "Pendiente" || t.Estado == "En curso")
                && (gestiona || t.AsignadoUsuarioId == usuario))
            .OrderBy(t => t.FechaPrevista).ThenBy(t => t.Id)
            .Select(t => new TareaCampoVista(t.Id, t.Tipo, t.Descripcion, t.Version))
            .ToListAsync();
        TareaNoDisponibleVista? noDisponible = null;
        if (tareaAbiertaId is int id && !tareas.Any(t => t.Id == id))
        {
            var anterior = await db.Tareas.AsNoTracking()
                .Where(t => t.Id == id && t.CampanaId == campanaId)
                .Select(t => new { t.Estado, t.AsignadoUsuarioId })
                .SingleOrDefaultAsync();
            var motivo = "La tarea dejó de estar disponible para tu cuenta.";
            if (anterior is not null)
            {
                if (!gestiona && anterior.AsignadoUsuarioId != usuario)
                    motivo = "La tarea ya no está asignada a tu cuenta.";
                else if (anterior.Estado is "Finalizada" or "Cancelada")
                    motivo = $"La tarea está {anterior.Estado.ToLowerInvariant()}.";
            }
            noDisponible = new(id, motivo);
        }
        return new(campana.Id, campana.Nombre, potrero.Nombre, establecimiento.Nombre,
            rol != RolEmpresa.Contratista, tareas, noDisponible, potrero.Id);
    }

    public async Task<int> GuardarEvento(ClaimsPrincipal actor, int campanaId, int? id, EventoInput input)
    {
        Validar(input);
        Texto(input.Tipo, "el tipo", 2);
        Texto(input.Descripcion, "la descripción", 5);
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var (c, _, rol, empresa) = await AccesoCampana(db, actor, campanaId);
        if (rol == RolEmpresa.Contratista)
            throw new ReglaException("El contratista registra jornadas de las tareas asignadas.", 403);
        var operacion = new
        {
            campanaId,
            id,
            input
        };

        if (!id.HasValue && await Reintento(db, actor, input.OperacionId, "Evento", operacion) is int anterior)
            return anterior;
        await AccesoCampana(db, actor, campanaId, abierta: true);
        var ahora = DateTimeOffset.UtcNow;
        if (!FechaOperativa.OcurrenciaValida(input.FechaOcurrencia, ahora))
            throw new ReglaException("La fecha de ocurrencia debe ser válida y no futura.");
        FechaEnCampana(FechaOperativa.Dia(input.FechaOcurrencia), c, ahora);
        var e = id.HasValue ? await db.Eventos.SingleOrDefaultAsync(e => e.Id == id && e.CampanaId == campanaId)
            ?? throw new ReglaException("No se encontró el evento.", 404) : new Evento { CampanaId = campanaId, AutorId = UsuarioId(actor), Autor = actor.Identity!.Name! };

        if (id.HasValue)
        {
            if (!Gestiona(rol) && e.AutorId != UsuarioId(actor))
                throw new ReglaException("Solo podés corregir tus observaciones.", 403);
            VersionActual(e.Version, input.Version);
            if (!e.Activo)
                throw new ReglaException("El evento está inactivo.");
        }
        var motivo = id.HasValue ? Motivo(input.Motivo) : "Observación registrada";
        var antes = id.HasValue ? JsonSerializer.Serialize(Vista(e)) : null;
        var nuevasFotos = PrepararFotos(actor, input.Fotos);
        e.Tipo = input.Tipo.Trim();
        e.Descripcion = input.Descripcion.Trim();
        e.FechaOcurrencia = input.FechaOcurrencia;
        e.Latitud = input.Latitud;
        e.Longitud = input.Longitud;
        e.Version = Guid.NewGuid();
        if (!id.HasValue)
            db.Eventos.Add(e);
        await db.SaveChangesAsync();
        foreach (var foto in nuevasFotos)
        {
            foto.EventoId = e.Id;
            db.Fotografias.Add(foto);
        }
        await db.SaveChangesAsync();
        if (!id.HasValue)
            RegistrarOperacion(db, actor, input.OperacionId, "Evento", operacion, e.Id);
        await RegistrarCambio(db, actor, empresa, "Evento", e.Id, id.HasValue ? "Rectificación" : "Alta", antes, Vista(e), motivo);
        foreach (var foto in nuevasFotos)
            await RegistrarCambio(db, actor, empresa, "Fotografía", foto.Id, "Captura conservada", null, Vista(foto), "Archivo original y metadatos recibidos; no se reemplaza evidencia anterior");
        await tx.CommitAsync();
        return e.Id;
    }

    private static List<Fotografia> PrepararFotos(ClaimsPrincipal actor, List<FotoInput> fotos)
    {
        if (fotos is null || fotos.Count > 3)
            throw new ReglaException("Adjuntá hasta tres fotos por envío.");
        List<Fotografia> resultado = [];
        long total = 0;

        foreach (var f in fotos)
        {
            Validar(f);
            Texto(f.AutorCaptura, "el autor de captura");
            Texto(f.OrigenDatos, "el origen de los datos de captura");
            if (f.FechaCaptura == default(DateTimeOffset) || f.FechaCaptura > DateTimeOffset.UtcNow.AddMinutes(5))
                throw new ReglaException("Revisá la fecha de captura de la foto.");
            if ((f.Base64?.Length ?? 0) > 7_000_000)
                throw new ReglaException("Cada foto puede ocupar hasta 5 MB.");
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(f.Base64 ?? "");
            }
            catch (FormatException) { throw new ReglaException("La foto no tiene un formato válido."); }
            total += bytes.Length;
            if (bytes.Length < 12 || bytes.Length > 5_000_000 || total > 12_000_000)
                throw new ReglaException("Fotos de hasta 5 MB cada una y 12 MB por envío.");
            var tipo = bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff ? "image/jpeg"
                : bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "image/png"
                : Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP" ? "image/webp" : null;
            if (tipo is null)
                throw new ReglaException("Usá fotos JPEG, PNG o WebP. No se aceptan SVG ni archivos ejecutables.");
            resultado.Add(new()
            {
                Contenido = bytes,
                TipoContenido = tipo,
                HuellaSha256 = Convert.ToHexString(SHA256.HashData(bytes)),
                AutorCaptura = f.AutorCaptura.Trim(),
                FechaCaptura = f.FechaCaptura,
                Latitud = f.Latitud,
                Longitud = f.Longitud,
                OrigenDatos = f.OrigenDatos.Trim(),
                CargadaPor = actor.Identity!.Name!
            });
        }
        return resultado;
    }

    public async Task<Fotografia> Foto(ClaimsPrincipal actor, int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var f = await db.Fotografias.AsNoTracking().SingleOrDefaultAsync(f => f.Id == id) ?? throw new ReglaException("No se encontró la foto.", 404);
        var e = await db.Eventos.SingleAsync(e => e.Id == f.EventoId);
        var (_, _, rol, _) = await AccesoCampana(db, actor, e.CampanaId);
        if (rol == RolEmpresa.Contratista && !await db.Tareas.AnyAsync(t => t.EventoId == e.Id && t.AsignadoUsuarioId == UsuarioId(actor)))
            throw new ReglaException("No se encontró la foto.", 404);
        return f;
    }

    public async Task EstadoEvento(ClaimsPrincipal actor, int id, EstadoInput input)
    {
        var motivo = Motivo(input.Motivo);
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var e = await db.Eventos.SingleOrDefaultAsync(e => e.Id == id) ?? throw new ReglaException("No se encontró el evento.", 404);
        var (_, _, _, empresa) = await AccesoCampana(db, actor, e.CampanaId, gestionar: true, abierta: true);
        VersionActual(e.Version, input.Version);
        var antes = JsonSerializer.Serialize(Vista(e));
        e.Activo = !e.Activo;
        e.Version = Guid.NewGuid();
        await RegistrarCambio(db, actor, empresa, "Evento", id, e.Activo ? "Reactivación" : "Inactivación", antes, Vista(e), motivo);
        await tx.CommitAsync();
    }
}
