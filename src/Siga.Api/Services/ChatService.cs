using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record PotreroChat(int Id, string Nombre, string Establecimiento, string Empresa);
public record FuenteChat(string Titulo, string Detalle, string Ruta, string? Registrada = null, string? Recibida = null);
public record RespuestaChat(string Texto, List<FuenteChat> Fuentes, List<Guid>? Recibidas = null);
public record ConsultaChatInput(string Pregunta, int? PotreroId = null, int? CampanaId = null,
    bool LimitarPotrero = false, List<Guid>? Pendientes = null);

public partial class CatalogoService
{
    public async Task<List<PotreroChat>> PotrerosChat(ClaimsPrincipal actor)
    {
        var lista = new List<PotreroChat>();
        foreach (var empresa in await Empresas(actor))
            foreach (var establecimiento in await Establecimientos(actor, empresa.Id))
                foreach (var potrero in await Potreros(actor, establecimiento.Id))
                    lista.Add(new(potrero.Id, potrero.Nombre, establecimiento.Nombre, empresa.Nombre));
        return lista;
    }

    public async Task<RespuestaChat> ConsultarChat(ClaimsPrincipal actor, ConsultaChatInput consulta)
    {
        var pregunta = consulta.Pregunta;
        if (string.IsNullOrWhiteSpace(pregunta) || pregunta.Length > 300)
            throw new ReglaException("Escribí una pregunta de hasta 300 caracteres.");
        if (consulta.Pendientes is { Count: > 20 })
            throw new ReglaException("Se pueden consultar hasta 20 pendientes por vez.");

        var texto = BusquedaObservacion.Normalizar(pregunta);
        if (Regex.IsMatch(texto, @"\b(analiz\w*|diagnostic\w*|describ\w*)\b") &&
            (texto.Contains("foto") || texto.Contains("imagen") || texto.Contains("diagnostic")))
            return new("Análisis de fotos no disponible. Podés consultar las observaciones registradas.", []);
        if (BusquedaObservacion.ConsultaTareas(texto))
            return await TareasChat(actor);

        var minutos = BusquedaObservacion.MinutosRecientes(texto);
        var reciente = minutos.HasValue;
        var observacion = texto.Contains("observacion") || texto.Contains("llego") ||
            texto.Contains("recib") || texto.Contains("envi") || reciente || texto.Contains("buscar");
        if (!observacion && (texto.Contains("tarea") || texto.Contains("pendientes")))
            return await TareasChat(actor);
        if (!observacion)
            return new("Puedo buscar observaciones por descripción, consultar las recibidas recientemente o mostrar tareas pendientes.", []);

        var terminos = BusquedaObservacion.Terminos(pregunta);
        // Una consulta general reciente o de una descripción concreta abarca todos los accesos.
        var limitar = consulta.LimitarPotrero || texto.Contains("este potrero") ||
            texto.Contains("esta campana") || (!reciente && terminos.Length == 0);
        var potreroId = consulta.PotreroId;
        if (potreroId is null && consulta.CampanaId is int id)
            potreroId = (await Cuaderno(actor, id)).Potrero.Id;
        if (limitar && potreroId is null)
            return new("Elegí un potrero para consultar sus observaciones, o buscá una descripción o las recibidas recientemente.", []);

        var potreros = await PotrerosChat(actor);
        if (potreroId.HasValue && !potreros.Any(p => p.Id == potreroId))
            throw new ReglaException("No se encontró el potrero en tus accesos.", 404);
        if (limitar)
            potreros = potreros.Where(p => p.Id == potreroId).ToList();

        var registros = new List<(EventoVista Evento, CampanaVista Campana, PotreroChat Potrero)>();
        foreach (var potrero in potreros)
            foreach (var campana in await Campanas(actor, potrero.Id))
            {
                var cuaderno = await Cuaderno(actor, campana.Id);
                registros.AddRange(cuaderno.Eventos.Where(e => e.Activo).Select(e => (e, campana, potrero)));
            }

        var recibidas = new List<Guid>();
        if (consulta.Pendientes is { Count: > 0 })
        {
            var usuario = UsuarioId(actor);
            var idsAutorizados = registros.Select(r => r.Evento.Id).ToHashSet();
            await using var db = await factory.CreateDbContextAsync();
            var operaciones = await db.OperacionesCampo.AsNoTracking()
                .Where(o => o.UsuarioId == usuario && o.Tipo == "Evento" && consulta.Pendientes.Contains(o.OperacionId))
                .ToListAsync();
            recibidas = operaciones.Where(o => idsAutorizados.Contains(o.RegistroId)).Select(o => o.OperacionId).ToList();
        }

        var ahora = DateTime.UtcNow;
        var encontrados = registros.Where(r =>
            (!reciente || (r.Evento.FechaRecepcionUtc >= ahora.AddMinutes(-minutos!.Value) && r.Evento.FechaRecepcionUtc <= ahora)) &&
            (terminos.Length == 0 || BusquedaObservacion.Coincide(r.Evento.Descripcion, terminos)))
            .OrderByDescending(r => r.Evento.FechaRecepcionUtc).ThenByDescending(r => r.Evento.Id).ToList();

        var fuentes = encontrados.Take(20).Select(r => new FuenteChat(
            r.Evento.Tipo + " · " + Acortar(r.Evento.Descripcion),
            $"{r.Potrero.Nombre} · {r.Potrero.Establecimiento} · {r.Campana.Nombre} · {r.Evento.Fotos.Count} foto(s)",
            $"/campanas/{r.Campana.Id}/cuaderno#observacion-{r.Evento.Id}",
            FechaOperativa.EnUruguay(r.Evento.FechaOcurrencia).ToString("dd/MM/yyyy HH:mm:ss"),
            FechaOperativa.RecepcionEnUruguay(r.Evento.FechaRecepcionUtc).ToString("dd/MM/yyyy HH:mm:ss"))).ToList();

        var ventana = reciente ? $"En los últimos {minutos} minutos (por recepción del servidor)" : "En tus registros autorizados";
        var respuesta = encontrados.Count switch
        {
            0 => $"{ventana} no encontré observaciones que coincidan. No puedo confirmar ese envío.",
            1 => $"{ventana} encontré una observación coincidente. Su recepción está registrada en SIGA.",
            _ => $"{ventana} encontré {encontrados.Count} observaciones coincidentes." +
                (terminos.Length > 0 ? " ¿Cuál de estas buscás?" : "")
        };
        if (terminos.Length > 0 && encontrados.Count > 0)
            respuesta += " Una coincidencia por descripción no identifica por sí sola el envío de este dispositivo.";
        if (encontrados.Count > 20)
            respuesta += " Muestro las 20 recibidas más recientemente.";
        return new(respuesta, fuentes, recibidas);
    }

    private async Task<RespuestaChat> TareasChat(ClaimsPrincipal actor)
    {
        var usuario = UsuarioId(actor);
        var registros = new List<(TareaVista Tarea, CuadernoVista Cuaderno)>();
        foreach (var potrero in await PotrerosChat(actor))
            foreach (var campana in (await Campanas(actor, potrero.Id)).Where(c => c.FechaCierre is null))
            {
                var cuaderno = await Cuaderno(actor, campana.Id);
                registros.AddRange(cuaderno.Tareas.Where(t => (t.Estado is "Pendiente" or "En curso") &&
                    (cuaderno.PuedeGestionar || t.AsignadoUsuarioId == usuario)).Select(t => (t, cuaderno)));
            }

        var fuentes = registros.OrderBy(r => r.Tarea.FechaPrevista).Take(20)
            .Select(r => new FuenteChat(
                $"{r.Tarea.Tipo} · {r.Tarea.Estado}",
                $"{r.Tarea.FechaPrevista:dd/MM/yyyy} · {r.Cuaderno.Establecimiento.Nombre} / {r.Cuaderno.Potrero.Nombre} / {r.Cuaderno.Campana.Nombre} · {Acortar(r.Tarea.Descripcion)}",
                $"/campanas/{r.Cuaderno.Campana.Id}/cuaderno")).ToList();
        return new($"Hay {registros.Count} tareas vigentes asignadas a vos o que podés gestionar. " +
            (registros.Count > 20 ? "Muestro las 20 primeras por fecha prevista." : ""), fuentes);
    }

    private static string Acortar(string texto) => texto.Length <= 240 ? texto : texto[..240] + "…";
}
