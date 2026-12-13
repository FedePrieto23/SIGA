using System.Security.Claims;
using System.Text.RegularExpressions;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record DetalleFuenteChat(string Titulo, string Detalle);

public partial class CatalogoService
{
    private static bool TareaPendienteVisible(CuadernoVista cuaderno, TareaVista tarea, string usuario) =>
        cuaderno.Campana.FechaCierre is null && (tarea.Estado is "Pendiente" or "En curso") &&
        (cuaderno.PuedeGestionar || tarea.AsignadoUsuarioId == usuario);

    private static string TotalesCampana(CuadernoVista cuaderno) =>
        !cuaderno.PuedeVerCostos ? "Tu cuenta no tiene permiso para consultar costos." :
        cuaderno.Costos.Count == 0 ? "Sin costos registrados." :
        string.Join(" · ", cuaderno.Costos.OrderBy(c => c.Moneda).Select(c => $"{c.Moneda} {c.Total:N2}"));

    private static FuenteChat FuenteEvento(EventoVista evento, CampanaVista campana, PotreroChat potrero) =>
        new(evento.Tipo + " · " + Acortar(evento.Descripcion),
            $"{potrero.Nombre} · {potrero.Establecimiento} · {campana.Nombre} · {evento.Fotos.Count} foto(s)",
            $"/campanas/{campana.Id}/cuaderno#observacion-{evento.Id}",
            FechaOperativa.EnUruguay(evento.FechaOcurrencia).ToString("dd/MM/yyyy HH:mm:ss"),
            FechaOperativa.RecepcionEnUruguay(evento.FechaRecepcionUtc).ToString("dd/MM/yyyy HH:mm:ss"),
            campana.Id, evento.Id, evento.Fotos.Where(f => GeminiDemoService.EsFotoDemo(f.HuellaSha256)).Select(f => f.Id).ToList());

    private static FuenteChat FuenteCampana(CampanaVista campana, string detalle, string seccion = "observaciones", string etiqueta = "Ver campaña") =>
        new(campana.Nombre, detalle, $"/campanas/{campana.Id}/cuaderno?seccion={seccion}", CampanaId: campana.Id, Etiqueta: etiqueta);

    private static FuenteChat FuenteTarea(TareaVista tarea, CuadernoVista cuaderno) =>
        new($"{tarea.Tipo} · {tarea.Estado}",
            $"{tarea.FechaPrevista:dd/MM/yyyy} · {cuaderno.Establecimiento.Nombre} / {cuaderno.Potrero.Nombre} / {cuaderno.Campana.Nombre} · {Acortar(tarea.Descripcion)}",
            $"/campanas/{cuaderno.Campana.Id}/cuaderno?seccion=tareas&tarea={tarea.Id}",
            CampanaId: cuaderno.Campana.Id, TareaId: tarea.Id, Etiqueta: "Ver tarea");

    private sealed record ContextoChat(PotreroChat? Potrero, CuadernoVista? Campana, string? Duda);

    private async Task<ContextoChat> ResolverContextoChat(ClaimsPrincipal actor, ConsultaChatInput consulta)
    {
        var texto = BusquedaObservacion.Normalizar(consulta.Pregunta);
        var potreros = await PotrerosChat(actor);
        var campana = consulta.CampanaId is int cid ? await Cuaderno(actor, cid) : null;
        var potreroId = consulta.PotreroId ?? campana?.Potrero.Id;

        if (potreroId.HasValue && !potreros.Any(p => p.Id == potreroId))
            throw new ReglaException("No se encontró el potrero en tus accesos.", 404);
        if (campana is not null && campana.Potrero.Id != potreroId)
            throw new ReglaException("La campaña no corresponde al potrero seleccionado.", 400);

        var coincidencias = potreros.Where(p => Menciona(texto, p.Nombre)).ToList();

        if (coincidencias.Count > 0)
        {
            var longitud = coincidencias.Max(p => p.Nombre.Length);
            coincidencias = coincidencias.Where(p => p.Nombre.Length == longitud).ToList();
            var porEstablecimiento = coincidencias.Where(p => Menciona(texto, p.Establecimiento)).ToList();

            if (porEstablecimiento.Count > 0)
                coincidencias = porEstablecimiento;
            if (consulta.LimitarPotrero)
                coincidencias = coincidencias.Where(p => p.Id == potreroId).ToList();

            if (coincidencias.Count > 1)
                return new(null, null, "Hay más de un potrero con ese nombre. ¿Cuál querés consultar? " +
                    string.Join(" · ", coincidencias.Select(p => $"{p.Nombre} — {p.Establecimiento} ({p.Empresa})")) +
                    ". Elegí uno en el selector o indicá su establecimiento.");
            if (coincidencias.Count == 0)
                return new(null, null, "El nombre no coincide con tu selección. Elegí el potrero que querés consultar.");

            var elegido = coincidencias[0];
            return new(elegido, campana?.Potrero.Id == elegido.Id ? campana : null, null);
        }

        if (Regex.IsMatch(texto, @"\bpotrero\s+(?!actual\b|seleccionado\b|de\b|del\b|en\b|que\b|tiene\b|hay\b|esta\b|con\b|y\b|por\b)\w+") &&
            !Regex.IsMatch(texto, @"\b(?:este|ese|mi|el mismo) potrero\b"))
            return new(null, null, "No encontré ese potrero en tus accesos. Elegí uno de los potreros autorizados.");
        if (potreroId is int id)
            return new(potreros.Single(p => p.Id == id), campana, null);

        return new(null, null, "¿Cuál potrero querés consultar? Abrí su ficha o campaña, escribí su nombre o elegilo en el selector.");
    }

    private static bool Menciona(string texto, string nombre) =>
        !string.IsNullOrWhiteSpace(nombre) && Regex.IsMatch(texto,
            $@"(?<!\w){Regex.Escape(BusquedaObservacion.Normalizar(nombre.Trim()))}(?!\w)");

    private async Task<RespuestaChat> AyudaChat(ClaimsPrincipal actor, ConsultaChatInput consulta, string tema, string modo)
    {
        if (tema == GuiaChat.Resumen)
            return await ResumenPotreroChat(actor, consulta, modo);

        var explicacion = GuiaChat.Explicar(tema);

        if (tema == GuiaChat.Mapa)
            return new(explicacion, [new("Mapa de SIGA", "Pantalla web", "/mapa/", Etiqueta: "Abrir mapa")], Modo: modo);
        if (tema == GuiaChat.Sincronizar)
            return new(explicacion, [new("Campo", "Pantalla web de trabajo en campo", "/campo/", Etiqueta: "Abrir Campo")], Modo: modo);
        if (tema is not (GuiaChat.Asignar or GuiaChat.Costos or GuiaChat.Observar or GuiaChat.Jornada or GuiaChat.Campanas
            or GuiaChat.EstadoTarea or GuiaChat.Evaluacion or GuiaChat.Potreros))
            return new(explicacion, [], Modo: modo);

        var contexto = await ResolverContextoChat(actor, consulta);

        if (contexto.Potrero is null)
            return new(explicacion + " " + contexto.Duda, [], Modo: modo);

        if (tema == GuiaChat.Potreros)
        {
            var potrero = await Potrero(actor, contexto.Potrero.Id);
            return new(explicacion, [new(contexto.Potrero.Establecimiento, "Potreros del establecimiento",
                $"/establecimientos/{potrero.EstablecimientoId}", Etiqueta: "Ver potreros")], Modo: modo);
        }

        if (tema == GuiaChat.Campanas)
            return new(explicacion, [new(contexto.Potrero.Nombre, "Campañas del potrero",
                $"/potreros/{contexto.Potrero.Id}/campanas", Etiqueta: "Ver campañas")], Modo: modo);

        if (contexto.Campana is null)
            return new(explicacion + " Elegí la campaña para ver su cuaderno.",
                (await Campanas(actor, contexto.Potrero.Id)).Take(10)
                    .Select(c => FuenteCampana(c, c.FechaCierre is null ? "Abierta" : "Cerrada")).ToList(), Modo: modo);

        var cuaderno = contexto.Campana;
        var actual = cuaderno.Campana;
        var fuente = tema switch
        {
            GuiaChat.Costos when cuaderno.PuedeVerCostos => FuenteCampana(actual, TotalesCampana(cuaderno), "costos", "Ver costos"),
            GuiaChat.Asignar or GuiaChat.Jornada or GuiaChat.EstadoTarea or GuiaChat.Evaluacion => FuenteCampana(actual, actual.FechaCierre is null ? "Abierta" : "Cerrada",
                "tareas", "Ver tareas y jornadas"),
            _ => FuenteCampana(actual, actual.FechaCierre is null ? "Abierta" : "Cerrada")
        };

        if (tema == GuiaChat.Costos)
            explicacion += $" Costos de {actual.Nombre}: {TotalesCampana(cuaderno)}";
        if (tema == GuiaChat.Asignar && (!cuaderno.PuedeGestionar || actual.FechaCierre.HasValue))
            explicacion += " En esta campaña tu cuenta no puede planificar tareas o la campaña está cerrada.";

        return new(explicacion, [fuente], Modo: modo);
    }

    private async Task<RespuestaChat> ResumenPotreroChat(ClaimsPrincipal actor, ConsultaChatInput consulta, string modo)
    {
        var contexto = await ResolverContextoChat(actor, consulta);

        if (contexto.Potrero is not PotreroChat p)
            return new(contexto.Duda!, [], Modo: modo);

        var usuario = UsuarioId(actor);
        var ficha = await Potrero(actor, p.Id);
        var campanas = await Campanas(actor, p.Id);
        var cuadernos = new List<CuadernoVista>();

        foreach (var campana in campanas)
            cuadernos.Add(await Cuaderno(actor, campana.Id));

        var tareas = cuadernos.SelectMany(c => c.Tareas.Where(t => TareaPendienteVisible(c, t, usuario))
            .Select(t => (Tarea: t, Cuaderno: c))).OrderBy(t => t.Tarea.FechaPrevista).ThenBy(t => t.Tarea.Id).ToList();
        var observaciones = cuadernos.SelectMany(c => c.Eventos.Where(e => e.Activo)
            .Select(e => (Evento: e, Campana: c.Campana))).OrderByDescending(e => e.Evento.FechaOcurrencia)
            .ThenByDescending(e => e.Evento.Id).ToList();
        var abiertas = campanas.Count(c => c.FechaCierre is null);
        var texto = $"Resumen de {p.Nombre} · {p.Establecimiento} ({p.Empresa}). Superficie: {ficha.SuperficieHectareas:N2} ha. " +
            $"Campañas: {campanas.Count} ({abiertas} abiertas y {campanas.Count - abiertas} cerradas). " +
            $"Tareas pendientes o en curso visibles para tu cuenta: {tareas.Count}. Observaciones activas: {observaciones.Count}. " +
            "Muestro las primeras 5 campañas, las próximas 7 tareas y las últimas 8 observaciones por ocurrencia.";

        if (tareas.Count == 0)
            texto += " No hay tareas pendientes en tus accesos.";
        if (observaciones.Count == 0)
            texto += " No hay observaciones registradas en tus accesos.";

        var fuentes = campanas.OrderBy(c => c.FechaCierre.HasValue).ThenByDescending(c => c.FechaInicio).Take(5)
            .Select(c => FuenteCampana(c, $"{c.Cultivo} · {(c.FechaCierre.HasValue ? "Cerrada" : "Abierta")} · desde {c.FechaInicio:dd/MM/yyyy}")).ToList();
        fuentes.AddRange(tareas.Take(7).Select(t => FuenteTarea(t.Tarea, t.Cuaderno)));
        fuentes.AddRange(observaciones.Take(8).Select(e => FuenteEvento(e.Evento, e.Campana, p)));

        return new(texto, fuentes, Modo: modo);
    }

    public async Task<DetalleFuenteChat> CampanaChat(ClaimsPrincipal actor, int id)
    {
        var cuaderno = await Cuaderno(actor, id);
        var usuario = UsuarioId(actor);
        var c = cuaderno.Campana;
        return new(c.Nombre, $"{cuaderno.Establecimiento.Nombre} · {cuaderno.Potrero.Nombre} · {c.Cultivo} · " +
            $"{(c.FechaCierre.HasValue ? "Cerrada" : "Abierta")} · desde {c.FechaInicio:dd/MM/yyyy}. " +
            $"Tareas pendientes visibles: {cuaderno.Tareas.Count(t => TareaPendienteVisible(cuaderno, t, usuario))}. " +
            $"Observaciones activas: {cuaderno.Eventos.Count(e => e.Activo)}. Costos: {TotalesCampana(cuaderno)}");
    }

    public async Task<DetalleFuenteChat> TareaChat(ClaimsPrincipal actor, int campana, int id)
    {
        var cuaderno = await Cuaderno(actor, campana);
        var usuario = UsuarioId(actor);
        var tarea = cuaderno.Tareas.SingleOrDefault(t => t.Id == id && (cuaderno.PuedeGestionar || t.AsignadoUsuarioId == usuario))
            ?? throw new ReglaException("No se encontró la tarea en tus accesos.", 404);

        return new(tarea.Tipo, $"{cuaderno.Campana.Nombre} · {tarea.Estado} · prevista {tarea.FechaPrevista:dd/MM/yyyy}. {tarea.Descripcion}");
    }
}
