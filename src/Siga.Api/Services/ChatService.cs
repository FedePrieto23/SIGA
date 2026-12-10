using System.Globalization;
using System.Security.Claims;
using System.Text;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record PotreroChat(int Id, string Nombre, string Establecimiento, string Empresa);
public record FuenteChat(string Titulo, string Detalle, string Ruta);
public record RespuestaChat(string Texto, List<FuenteChat> Fuentes);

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

    public async Task<RespuestaChat> ConsultarChat(ClaimsPrincipal actor, string pregunta, int? potreroId, int? campanaId)
    {
        if (string.IsNullOrWhiteSpace(pregunta) || pregunta.Length > 300)
            throw new ReglaException("Escribí una pregunta de hasta 300 caracteres.");
        var texto = string.Concat(pregunta.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

        if (texto.Contains("foto") || texto.Contains("imagen") || texto.Contains("diagnostic"))
            return new("Análisis de fotos no disponible. Podés consultar las observaciones registradas en un potrero.", []);
        if (texto.Contains("tarea") || texto.Contains("pendientes"))
            return await TareasChat(actor);
        if (!texto.Contains("observacion") && !texto.Contains("observaciones"))
            return new("Puedo consultar tareas pendientes y observaciones registradas. Escribí una de esas preguntas.", []);

        if (potreroId is null && campanaId is int id)
            potreroId = (await Cuaderno(actor, id)).Potrero.Id;
        if (potreroId is null)
            return new("Elegí un potrero para consultar sus observaciones.", []);

        var potreros = await PotrerosChat(actor);
        var potrero = potreros.SingleOrDefault(p => p.Id == potreroId)
            ?? throw new ReglaException("No se encontró el potrero en tus accesos.", 404);
        var registros = new List<(EventoVista Evento, CampanaVista Campana)>();
        foreach (var campana in await Campanas(actor, potrero.Id))
        {
            var cuaderno = await Cuaderno(actor, campana.Id);
            registros.AddRange(cuaderno.Eventos.Where(e => e.Activo).Select(e => (e, campana)));
        }

        var fuentes = registros.OrderByDescending(r => r.Evento.FechaOcurrencia).Take(20)
            .Select(r => new FuenteChat(
                $"{r.Evento.Tipo} · {FechaOperativa.Dia(r.Evento.FechaOcurrencia):dd/MM/yyyy}",
                $"{Acortar(r.Evento.Descripcion)} · {r.Campana.Nombre} · {r.Evento.Fotos.Count} foto(s)",
                $"/campanas/{r.Campana.Id}/cuaderno")).ToList();
        return new($"En {potrero.Nombre} ({potrero.Establecimiento}) hay {registros.Count} observaciones activas que podés consultar. " +
            (registros.Count > 20 ? "Muestro las 20 más recientes." : ""), fuentes);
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
