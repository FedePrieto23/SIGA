using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record PotreroChat(int Id, string Nombre, string Establecimiento, string Empresa);
public record FuenteChat(string Titulo, string Detalle, string Ruta, string? Registrada = null,
    string? Recibida = null, int? CampanaId = null, int? ObservacionId = null, List<int>? FotosDemo = null,
    int? TareaId = null, string? Etiqueta = null);
public record DetalleObservacionChat(string Tipo, string Descripcion, string Registrada, string Recibida, string Campana,
    string Potrero, bool Activa, List<int> FotosDemo);
public record RespuestaChat(string Texto, List<FuenteChat> Fuentes, List<Guid>? Recibidas = null, string Modo = "reglas");
public record ConsultaChatInput(string Pregunta, int? PotreroId = null, int? CampanaId = null,
    bool LimitarPotrero = false, List<Guid>? Pendientes = null, bool DemoIA = false);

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

    public async Task<RespuestaChat> ConsultarChat(ClaimsPrincipal actor, ConsultaChatInput consulta,
        GeminiDemoService? gemini = null, CancellationToken cancelacion = default)
    {
        var pregunta = consulta.Pregunta;

        if (string.IsNullOrWhiteSpace(pregunta) || pregunta.Length > 300)
            throw new ReglaException("Escribí una pregunta de hasta 300 caracteres.");
        if (consulta.Pendientes is { Count: > 20 })
            throw new ReglaException("Se pueden consultar hasta 20 pendientes por vez.");

        var texto = BusquedaObservacion.Normalizar(pregunta);

        var temas = GuiaChat.Temas(texto);

        if (temas.Count > 0)
        {
            var tema = temas[0];
            var modoAyuda = "reglas";

            if (consulta.DemoIA && gemini is not null && tema != GuiaChat.Uso)
            {
                var propuesta = await gemini.InterpretarAyuda(UsuarioId(actor), pregunta, temas, cancelacion);

                if (propuesta is not null)
                {
                    tema = propuesta;
                    modoAyuda = "gemini";
                }
            }

            return await AyudaChat(actor, consulta, tema, modoAyuda);
        }

        if (GuiaChat.EsCambio(texto))
            return new("El chat de SIGA es de lectura. No puedo modificar registros. Preguntame cómo realizar esa acción desde la pantalla correspondiente.", []);
        if (GuiaChat.EsAyuda(texto))
        {
            var posibles = GuiaChat.TemasPosibles(texto);

            if (consulta.DemoIA && gemini is not null && posibles.Count > 0)
            {
                var propuesta = await gemini.InterpretarAyuda(UsuarioId(actor), pregunta, posibles, cancelacion);

                if (propuesta is not null)
                    return await AyudaChat(actor, consulta, propuesta, "gemini");
            }

            return new(GuiaChat.Explicar("sin_guia"), []);
        }

        if (Regex.IsMatch(texto, @"\b(analiz\w*|diagnostic\w*|describ\w*)\b") &&
            (texto.Contains("foto") || texto.Contains("imagen") || texto.Contains("diagnostic")))
            return new(gemini?.Habilitada == true
                ? "Buscá la observación de demo y elegí Analizar foto junto a la imagen autorizada."
                : "Análisis de fotos no disponible. Podés consultar las observaciones registradas y ver la imagen de demo.", []);
        if (BusquedaObservacion.ConsultaTareas(texto))
            return await TareasChat(actor);

        var filtro = FiltroObservacionesChat.Interpretar(pregunta);
        var observacion = texto.Contains("observacion") || texto.Contains("llego") ||
            texto.Contains("recib") || texto.Contains("envi") || filtro.EsTemporal || texto.Contains("buscar") ||
            FiltroObservacionesChat.PideHora(texto);

        if (!observacion && (texto.Contains("tarea") || texto.Contains("pendientes")))
            return await TareasChat(actor);
        if (!observacion)
            return new("No tengo una respuesta verificada para esa consulta. Estoy enfocado en SIGA: puedo explicar cómo usarlo, resumir un potrero o buscar tareas y observaciones autorizadas.", []);

        var potreros = await PotrerosChat(actor);
        var potreroId = consulta.PotreroId;

        if (potreroId is null && consulta.CampanaId is int id)
            potreroId = (await Cuaderno(actor, id)).Potrero.Id;
        if (potreroId.HasValue && !potreros.Any(p => p.Id == potreroId))
            throw new ReglaException("No se encontró el potrero en tus accesos.", 404);

        var limitar = consulta.LimitarPotrero || texto.Contains("este potrero") ||
            texto.Contains("esta campana") || (!filtro.EsTemporal && filtro.Terminos.Length == 0);

        if (filtro.Potrero is string nombre)
        {
            var coincidencias = potreros.Where(p => BusquedaObservacion.Normalizar(p.Nombre.Trim()) == nombre &&
                (!consulta.LimitarPotrero || p.Id == potreroId)).ToList();

            if (coincidencias.Count == 0)
                return new("No encontré ese potrero en la selección de tus accesos.", []);
            if (coincidencias.Count > 1)
                return new("Hay más de un potrero con ese nombre. Elegí el establecimiento y potrero en el selector.", []);

            potreros = coincidencias;
        }
        else if (limitar)
        {
            if (potreroId is null)
                return new("Elegí un potrero para consultar sus observaciones, o buscá por descripción, fecha u hora.", []);

            potreros = potreros.Where(p => p.Id == potreroId).ToList();
        }

        var modo = "reglas";

        if (consulta.DemoIA && gemini is not null)
        {
            var interpretado = await gemini.Interpretar(UsuarioId(actor), pregunta, filtro, cancelacion);

            if (interpretado is not null)
            {
                filtro = interpretado;
                modo = "gemini";
            }
        }

        if (!filtro.Valido)
            return new("Indicá un día y un rango válido, por ejemplo hoy entre las 14 y las 16. El fin debe ser posterior al inicio.", [], Modo: modo);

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

        var ahora = DateTimeOffset.UtcNow;
        var encontrados = registros.Where(r => filtro.Incluye(r.Evento, ahora))
            .OrderByDescending(r => filtro.EsTemporal ? filtro.Instante(r.Evento) : FechaOperativa.RecepcionEnUruguay(r.Evento.FechaRecepcionUtc))
            .ThenByDescending(r => r.Evento.Id).ToList();

        var fuentes = encontrados.Take(20).Select(r => FuenteEvento(r.Evento, r.Campana, r.Potrero)).ToList();

        var envioConcreto = (filtro.PorRecepcion && filtro.Terminos.Length > 0 &&
            Regex.IsMatch(texto, @"\b(?:observacion|envio|llego|recibiste|envie)\b") &&
            !Regex.IsMatch(texto, @"\bobservaciones\b")) ||
            (consulta.Pendientes is { Count: > 0 } && !filtro.EsTemporal) ||
            Regex.IsMatch(texto, @"\b(?:ese|este|mi|el) envio\b");
        var ventana = filtro.Ventana(ahora);
        var respuesta = encontrados.Count switch
        {
            0 => $"{ventana} no encontré observaciones que coincidan." + (envioConcreto ? " No puedo confirmar ese envío." : ""),
            1 => $"{ventana} encontré una observación coincidente. Su recepción está registrada en SIGA.",
            _ => $"{ventana} encontré {encontrados.Count} observaciones coincidentes." +
                (filtro.Terminos.Length > 0 ? " ¿Cuál de estas buscás?" : "")
        };

        if (FiltroObservacionesChat.PideHora(texto) && encontrados.Count == 1)
        {
            var instante = filtro.Instante(encontrados[0].Evento);
            respuesta += filtro.PorRecepcion
                ? $" Recibida por SIGA el {instante:dd/MM/yyyy HH:mm:ss} (Uruguay)."
                : $" Ocurrió el {instante:dd/MM/yyyy HH:mm:ss} (Uruguay).";
        }

        if (envioConcreto && encontrados.Count > 0)
            respuesta += " Una coincidencia por descripción no identifica por sí sola el envío de este dispositivo.";
        if (encontrados.Count > 20)
            respuesta += filtro.EsTemporal && !filtro.PorRecepcion
                ? " Muestro las 20 ocurrencias más recientes del intervalo."
                : " Muestro las 20 recepciones más recientes.";

        return new(respuesta, fuentes, recibidas, modo);
    }

    public async Task<DetalleObservacionChat> ObservacionChat(ClaimsPrincipal actor, int campana, int id)
    {
        var datos = await Cuaderno(actor, campana);
        var evento = datos.Eventos.SingleOrDefault(e => e.Id == id)
            ?? throw new ReglaException("No se encontró la observación en tus accesos.", 404);

        return new(evento.Tipo, evento.Descripcion,
            FechaOperativa.EnUruguay(evento.FechaOcurrencia).ToString("dd/MM/yyyy HH:mm:ss"),
            FechaOperativa.RecepcionEnUruguay(evento.FechaRecepcionUtc).ToString("dd/MM/yyyy HH:mm:ss"),
            datos.Campana.Nombre, datos.Potrero.Nombre, evento.Activo,
            evento.Fotos.Where(f => GeminiDemoService.EsFotoDemo(f.HuellaSha256)).Select(f => f.Id).ToList());
    }

    private async Task<RespuestaChat> TareasChat(ClaimsPrincipal actor)
    {
        var usuario = UsuarioId(actor);
        var registros = new List<(TareaVista Tarea, CuadernoVista Cuaderno)>();

        foreach (var potrero in await PotrerosChat(actor))
            foreach (var campana in (await Campanas(actor, potrero.Id)).Where(c => c.FechaCierre is null))
            {
                var cuaderno = await Cuaderno(actor, campana.Id);
                registros.AddRange(cuaderno.Tareas.Where(t => TareaPendienteVisible(cuaderno, t, usuario)).Select(t => (t, cuaderno)));
            }

        var fuentes = registros.OrderBy(r => r.Tarea.FechaPrevista).Take(20)
            .Select(r => FuenteTarea(r.Tarea, r.Cuaderno)).ToList();

        return new($"Hay {registros.Count} tareas vigentes asignadas a vos o que podés gestionar. " +
            (registros.Count > 20 ? "Muestro las 20 primeras por fecha prevista." : ""), fuentes);
    }

    private static string Acortar(string texto) => texto.Length <= 240 ? texto : texto[..240] + "…";
}
