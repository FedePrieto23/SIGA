using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Web.Services;

public partial class CatalogoService
{
    public async Task<List<AvisoTareaVista>> AvisosTareas(ClaimsPrincipal actor)
    {
        var usuario = UsuarioId(actor);
        await using var db = await factory.CreateDbContextAsync();

        return await db.Tareas.AsNoTracking()
            .Where(t => t.AsignadoUsuarioId == usuario &&
                (t.Estado == "Pendiente" || t.Estado == "En curso") &&
                t.Campana.FechaCierre == null && t.Campana.Potrero.Activo &&
                t.Campana.Potrero.Establecimiento.Activo && t.Campana.Potrero.Establecimiento.Empresa.Activa &&
                db.PertenenciasEmpresa.Any(m => m.UsuarioId == usuario && m.Activa &&
                    m.EmpresaId == t.Campana.Potrero.Establecimiento.EmpresaId &&
                    (m.Rol == RolEmpresa.Administrador || db.AsignacionesEstablecimiento.Any(a =>
                        a.UsuarioId == usuario && a.EstablecimientoId == t.Campana.Potrero.EstablecimientoId))))
            .OrderBy(t => t.FechaPrevista).ThenBy(t => t.Id)
            .Select(t => new AvisoTareaVista(t.Id, t.Tipo, t.Campana.Nombre,
                t.Campana.Potrero.Nombre, t.Campana.Potrero.Establecimiento.Nombre,
                t.CampanaId, t.FechaPrevista, t.Descripcion, t.Estado))
            .ToListAsync();
    }

    private static object Datos(TareaAgricola t) => new
    {
        t.Id,
        t.CampanaId,
        t.EventoId,
        t.Tipo,
        t.Descripcion,
        t.FechaPrevista,
        t.AsignadoUsuarioId,
        t.Responsable,
        t.Externa,
        t.Estado,
        t.Creador,
        t.FechaRegistroUtc,
        t.Version
    };

    private static object Datos(Jornada j) => new
    {
        j.Id,
        j.TareaAgricolaId,
        j.Fecha,
        j.Ejecutor,
        j.TrabajoRealizado,
        j.Autor,
        j.FechaRecepcionUtc,
        j.CostoTrabajo,
        j.Moneda,
        j.Activa,
        j.Version,
        Recursos = j.Recursos.Where(r => r.Vigente).Select(r => new { r.Clase, r.Nombre, r.Cantidad, r.Unidad, r.CostoUnitario }).ToList()
    };

    private static object Datos(Evaluacion v) => new { v.Id, v.TareaAgricolaId, v.Fecha, v.Resultado, v.Observaciones, v.Evaluador, v.Activa, v.Version, v.FechaRegistroUtc };

    private static async Task ComprobarAsignado(ApplicationDbContext db, int establecimientoId, int empresaId, string? uid)
    {
        if (string.IsNullOrWhiteSpace(uid))
            return;

        var m = await db.PertenenciasEmpresa.SingleOrDefaultAsync(m => m.EmpresaId == empresaId && m.UsuarioId == uid && m.Activa);

        if (m is null || (m.Rol != RolEmpresa.Administrador && !await db.AsignacionesEstablecimiento.AnyAsync(a => a.EstablecimientoId == establecimientoId && a.UsuarioId == uid)))
            throw new ReglaException("La cuenta asignada debe tener acceso al establecimiento.");
    }

    public async Task<int> GuardarTarea(ClaimsPrincipal actor, int campanaId, int? id, TareaInput input)
    {
        Validar(input);
        Texto(input.Tipo, "el tipo", 2);
        Texto(input.Descripcion, "la descripción", 5);
        Texto(input.Responsable, "el responsable o contratista");
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var (c, p, _, empresa) = await AccesoCampana(db, actor, campanaId, gestionar: true);
        var operacion = new
        {
            campanaId,
            id,
            input
        };

        if (!id.HasValue && await Reintento(db, actor, input.OperacionId, "Tarea", operacion) is int anterior)
            return anterior;

        await AccesoCampana(db, actor, campanaId, gestionar: true, abierta: true);

        if (input.FechaPrevista < c.FechaInicio || input.FechaPrevista == default)
            throw new ReglaException("La fecha prevista no puede ser anterior a la apertura.");
        if (input.EventoId.HasValue && !await db.Eventos.AnyAsync(e => e.Id == input.EventoId && e.CampanaId == campanaId && e.Activo))
            throw new ReglaException("El evento de origen debe estar activo y pertenecer a esta campaña.");

        await ComprobarAsignado(db, p.EstablecimientoId, empresa, input.AsignadoUsuarioId);
        var t = id.HasValue ? await db.Tareas.SingleOrDefaultAsync(t => t.Id == id && t.CampanaId == campanaId)
            ?? throw new ReglaException("No se encontró la tarea.", 404) : new TareaAgricola { CampanaId = campanaId, Creador = actor.Identity!.Name! };

        if (id.HasValue)
        {
            VersionActual(t.Version, input.Version);

            if (t.Estado is "Finalizada" or "Cancelada")
                throw new ReglaException("Retomá primero la tarea antes de corregir su planificación.");
            if (await db.Jornadas.AnyAsync(j => j.TareaAgricolaId == t.Id) && (t.EventoId != input.EventoId || t.Externa != input.Externa))
                throw new ReglaException("Con jornadas registradas se conserva el evento de origen y el carácter interno o externo.");
        }

        var antes = id.HasValue ? JsonSerializer.Serialize(Datos(t)) : null;
        t.Tipo = input.Tipo.Trim();
        t.Descripcion = input.Descripcion.Trim();
        t.FechaPrevista = input.FechaPrevista;
        t.EventoId = input.EventoId;
        t.Responsable = input.Responsable.Trim();
        t.Externa = input.Externa;
        t.AsignadoUsuarioId = string.IsNullOrWhiteSpace(input.AsignadoUsuarioId) ? null : input.AsignadoUsuarioId;
        t.Version = Guid.NewGuid();

        if (!id.HasValue)
            db.Tareas.Add(t);

        await db.SaveChangesAsync();

        if (!id.HasValue)
            RegistrarOperacion(db, actor, input.OperacionId, "Tarea", operacion, t.Id);

        await RegistrarCambio(db, actor, empresa, "Tarea", t.Id, id.HasValue ? "Rectificación" : "Planificación", antes, Datos(t), id.HasValue ? Motivo(input.Motivo) : "Trabajo planificado");
        await tx.CommitAsync();
        return t.Id;
    }

    private async Task<TareaAgricola> AccesoTarea(ApplicationDbContext db, ClaimsPrincipal actor, int id)
    {
        var t = await db.Tareas.SingleOrDefaultAsync(t => t.Id == id) ?? throw new ReglaException("No se encontró la tarea.", 404);
        var (_, _, rol, _) = await AccesoCampana(db, actor, t.CampanaId);

        if (rol == RolEmpresa.Contratista && t.AsignadoUsuarioId != UsuarioId(actor))
            throw new ReglaException("No se encontró la tarea.", 404);

        return t;
    }

    public async Task<RevisionJornadaVista> ConsultarRevisionJornada(ClaimsPrincipal actor, int tareaId, Guid operacionId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var usuario = UsuarioId(actor);
        var operacion = await db.OperacionesCampo.FindAsync(usuario, operacionId);

        if (operacion is not null)
        {
            if (operacion.Tipo == "Jornada" && await db.Jornadas.AnyAsync(j =>
                j.Id == operacion.RegistroId && j.TareaAgricolaId == tareaId))
                return new("Recibida", "La jornada ya figura en SIGA.");

            return new("Bloqueada", "El identificador del pendiente ya pertenece a otro registro.");
        }

        try
        {
            var tarea = await AccesoTarea(db, actor, tareaId);
            var (_, _, rol, _) = await AccesoCampana(db, actor, tarea.CampanaId);
            ComprobarAsignacionJornada(actor, tarea, rol);

            if (tarea.Estado is "Finalizada" or "Cancelada")
                return new("Bloqueada", $"La tarea está {tarea.Estado.ToLowerInvariant()}.", EstadoTarea: tarea.Estado);

            await AccesoCampana(db, actor, tarea.CampanaId, abierta: true);
            return new("Disponible", "Revisá la tarea actual y confirmá el reenvío de tu jornada.",
                tarea.Version, tarea.Tipo, tarea.Descripcion, tarea.Estado);
        }
        catch (ReglaException ex) when (ex.Estado is 400 or 403 or 404 or 409)
        {
            var motivo = ex.Estado == 404
                ? "La tarea dejó de estar disponible para tu cuenta."
                : ex.Message;

            return new("Bloqueada", motivo);
        }
    }

    private static void ComprobarAsignacionJornada(ClaimsPrincipal actor, TareaAgricola tarea, RolEmpresa rol)
    {
        if (!Gestiona(rol) && tarea.AsignadoUsuarioId != UsuarioId(actor))
            throw new ReglaException("La tarea ya no está asignada a tu cuenta.", 403);
    }

    public async Task<int> GuardarJornada(ClaimsPrincipal actor, int tareaId, int? id, JornadaInput input,
        Guid? versionConfirmada = null)
    {
        Validar(input);
        Texto(input.Ejecutor, "quién realizó el trabajo");
        Texto(input.TrabajoRealizado, "el trabajo realizado", 5);

        if (input.Moneda is not ("UYU" or "USD"))
            throw new ReglaException("Elegí UYU o USD; los totales se muestran por separado.");
        if (input.Recursos is null || input.Recursos.Count > 30)
            throw new ReglaException("Ingresá hasta 30 recursos por jornada.");
        foreach (var r in input.Recursos)
        {
            Validar(r);
            Texto(r.Nombre, "el recurso");
            Texto(r.Unidad, "la unidad");

            if (r.Clase is not ("Insumo" or "Maquinaria"))
                throw new ReglaException("Elegí insumo o maquinaria.");
        }

        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var t = await AccesoTarea(db, actor, tareaId);
        var (c, _, rol, empresa) = await AccesoCampana(db, actor, t.CampanaId);
        ComprobarAsignacionJornada(actor, t, rol);

        if (!Gestiona(rol) && (input.CostoTrabajo != 0 || input.Recursos.Any(r => r.CostoUnitario != 0)))
            throw new ReglaException("Los costos los completa administración o agronomía.", 403);

        var operacion = new
        {
            tareaId,
            id,
            input
        };

        if (!id.HasValue && await Reintento(db, actor, input.OperacionId, "Jornada", operacion) is int anterior)
            return anterior;

        await AccesoCampana(db, actor, t.CampanaId, abierta: true);

        VersionActual(t.Version, versionConfirmada ?? input.VersionTarea);

        if (t.Estado is "Finalizada" or "Cancelada")
            throw new ReglaException("La tarea está finalizada o cancelada. El pendiente se conserva para revisión.", 409);

        FechaEnCampana(input.Fecha, c);

        if (t.EventoId.HasValue)
        {
            var e = await db.Eventos.SingleAsync(e => e.Id == t.EventoId);

            if (input.Fecha < FechaOperativa.Dia(e.FechaOcurrencia))
                throw new ReglaException("La intervención no puede preceder al evento que la originó.");
        }

        var j = id.HasValue ? await db.Jornadas.Include(j => j.Recursos).SingleOrDefaultAsync(j => j.Id == id && j.TareaAgricolaId == tareaId)
            ?? throw new ReglaException("No se encontró la jornada.", 404) : new Jornada { TareaAgricolaId = tareaId, Autor = actor.Identity!.Name! };

        if (id.HasValue)
        {
            if (!Gestiona(rol))
                throw new ReglaException("Las correcciones de jornadas corresponden a administración o agronomía.", 403);

            VersionActual(j.Version, input.Version);

            if (!j.Activa)
                throw new ReglaException("La jornada está inactiva.");
        }

        var antes = id.HasValue ? JsonSerializer.Serialize(Datos(j)) : null;
        j.Fecha = input.Fecha;
        j.Ejecutor = input.Ejecutor.Trim();
        j.TrabajoRealizado = input.TrabajoRealizado.Trim();
        j.CostoTrabajo = input.CostoTrabajo;
        j.Moneda = input.Moneda;
        j.Version = Guid.NewGuid();

        foreach (var r in j.Recursos)
            r.Vigente = false;

        j.Recursos.AddRange(input.Recursos.Select(r => new RecursoUtilizado { Clase = r.Clase, Nombre = r.Nombre.Trim(), Cantidad = r.Cantidad, Unidad = r.Unidad.Trim(), CostoUnitario = r.CostoUnitario }));
        var tareaAntes = JsonSerializer.Serialize(Datos(t));
        t.Estado = "En curso";
        t.Version = Guid.NewGuid();

        if (!id.HasValue)
            db.Jornadas.Add(j);

        await db.SaveChangesAsync();

        if (!id.HasValue)
            RegistrarOperacion(db, actor, input.OperacionId, "Jornada", operacion, j.Id);

        await RegistrarCambio(db, actor, empresa, "Jornada", j.Id, id.HasValue ? "Rectificación" : "Ejecución", antes, Datos(j), id.HasValue ? Motivo(input.Motivo) : "Jornada registrada; no finaliza automáticamente la tarea");
        await RegistrarCambio(db, actor, empresa, "Tarea", t.Id, "Avance por jornada", tareaAntes, Datos(t), "Ejecución registrada; la finalización y la evaluación son acciones separadas");
        await tx.CommitAsync();
        return j.Id;
    }

    public async Task EstadoTarea(ClaimsPrincipal actor, int id, TareaEstadoInput input)
    {
        var motivo = Motivo(input.Motivo);

        if (input.Estado is not ("Pendiente" or "En curso" or "Finalizada" or "Cancelada"))
            throw new ReglaException("Estado de tarea inválido.");

        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var t = await AccesoTarea(db, actor, id);
        var (_, _, _, empresa) = await AccesoCampana(db, actor, t.CampanaId, gestionar: true, abierta: true);
        VersionActual(t.Version, input.Version);

        if (t.Estado == input.Estado)
            throw new ReglaException("La tarea ya tiene ese estado.", 409);

        var tieneJornadas = await db.Jornadas.AnyAsync(j => j.TareaAgricolaId == id && j.Activa);

        if (input.Estado == "Finalizada" && !tieneJornadas)
            throw new ReglaException("Registrá al menos una jornada antes de finalizar.");
        if (input.Estado == "Pendiente" && tieneJornadas)
            throw new ReglaException("La tarea tiene trabajo registrado: corresponde En curso.");
        if (t.Estado == "Finalizada" && await db.Evaluaciones.AnyAsync(v => v.TareaAgricolaId == id && v.Activa))
            throw new ReglaException("Inactivá con motivo las evaluaciones antes de retomar o cancelar el trabajo.");

        var antes = JsonSerializer.Serialize(Datos(t));
        t.Estado = input.Estado;
        t.Version = Guid.NewGuid();
        await RegistrarCambio(db, actor, empresa, "Tarea", id, "Cambio de estado", antes, Datos(t), motivo);
        await tx.CommitAsync();
    }

    public async Task<int> GuardarEvaluacion(ClaimsPrincipal actor, int tareaId, int? id, EvaluacionInput input)
    {
        Validar(input);
        Texto(input.Observaciones, "las observaciones de la revisión", 5);

        if (input.Resultado is not ("Favorable" or "Parcial" or "Sin mejora" or "No concluyente"))
            throw new ReglaException("Resultado de evaluación inválido.");

        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var t = await AccesoTarea(db, actor, tareaId);
        var (_, _, _, empresa) = await AccesoCampana(db, actor, t.CampanaId, gestionar: true);

        if (t.Estado != "Finalizada")
            throw new ReglaException("La evaluación posterior requiere una tarea finalizada.");

        var fechas = await db.Jornadas.Where(j => j.TareaAgricolaId == tareaId && j.Activa).Select(j => j.Fecha).ToListAsync();

        if (fechas.Count == 0 || input.Fecha < fechas.Max() || input.Fecha > FechaOperativa.Hoy)
            throw new ReglaException("La evaluación debe ser posterior o igual a la última jornada, hasta hoy.");

        var v = id.HasValue ? await db.Evaluaciones.SingleOrDefaultAsync(v => v.Id == id && v.TareaAgricolaId == tareaId)
            ?? throw new ReglaException("No se encontró la evaluación.", 404) : new Evaluacion { TareaAgricolaId = tareaId, Evaluador = actor.Identity!.Name! };

        if (id.HasValue)
        {
            VersionActual(v.Version, input.Version);

            if (!v.Activa)
                throw new ReglaException("La evaluación está inactiva.");
        }

        var antes = id.HasValue ? JsonSerializer.Serialize(Datos(v)) : null;
        v.Fecha = input.Fecha;
        v.Resultado = input.Resultado;
        v.Observaciones = input.Observaciones.Trim();
        v.Version = Guid.NewGuid();

        if (!id.HasValue)
            db.Evaluaciones.Add(v);

        await db.SaveChangesAsync();
        await RegistrarCambio(db, actor, empresa, "Evaluación", v.Id, id.HasValue ? "Rectificación" : "Revisión posterior", antes, Datos(v), id.HasValue ? Motivo(input.Motivo) : "Resultado observado; ejecutar no implica resolver");
        await tx.CommitAsync();
        return v.Id;
    }

    public async Task InactivarRegistro(ClaimsPrincipal actor, string entidad, int id, EstadoInput input)
    {
        var motivo = Motivo(input.Motivo);
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        string antes;
        object despues;
        int empresa;

        if (entidad == "Jornada")
        {
            var j = await db.Jornadas.Include(j => j.Recursos).SingleOrDefaultAsync(j => j.Id == id) ?? throw new ReglaException("No se encontró la jornada.", 404);
            var t = await AccesoTarea(db, actor, j.TareaAgricolaId);
            (_, _, _, empresa) = await AccesoCampana(db, actor, t.CampanaId, gestionar: true, abierta: true);
            VersionActual(j.Version, input.Version);

            if (!j.Activa)
                throw new ReglaException("La jornada ya está inactiva.", 409);
            if (t.Estado == "Finalizada")
                throw new ReglaException("Retomá la tarea antes de rectificar sus jornadas.");

            antes = JsonSerializer.Serialize(Datos(j));
            j.Activa = false;
            j.Version = Guid.NewGuid();
            despues = Datos(j);
            t.Version = Guid.NewGuid();
        }
        else if (entidad == "Evaluación")
        {
            var v = await db.Evaluaciones.SingleOrDefaultAsync(v => v.Id == id) ?? throw new ReglaException("No se encontró la evaluación.", 404);
            var t = await AccesoTarea(db, actor, v.TareaAgricolaId);
            (_, _, _, empresa) = await AccesoCampana(db, actor, t.CampanaId, gestionar: true);
            VersionActual(v.Version, input.Version);

            if (!v.Activa)
                throw new ReglaException("La evaluación ya está inactiva.", 409);

            antes = JsonSerializer.Serialize(Datos(v));
            v.Activa = false;
            v.Version = Guid.NewGuid();
            despues = Datos(v);
        }
        else
            throw new ReglaException("Registro desconocido.", 404);

        await RegistrarCambio(db, actor, empresa, entidad, id, "Inactivación", antes, despues, motivo);
        await tx.CommitAsync();
    }
}
