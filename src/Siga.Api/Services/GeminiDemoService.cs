using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record AnalisisVisualChat(string QueSeVe, string Limites, string Revisar);
public record FotoAnalizadaChat(int Id, string Original, AnalisisVisualChat? Analisis, string Mensaje);
public record EstadoGeminiChat(bool Disponible, string Modelo);

public sealed class GeminiDemoService(IHttpClientFactory clientes, IConfiguration config, IHostEnvironment entorno)
{
    public const string Modelo = "gemini-3.5-flash-lite";
    public const string HuellaFotoDemo = "8A77F90432B481C0BDCAD37FF1CAD8DF668587EAFB79CDB15461C54E36C98A1D";
    private const string Direccion = "https://generativelanguage.googleapis.com/v1beta/models/" + Modelo + ":generateContent";
    private static readonly HashSet<string> Vocabulario = new(
        ("que cuales cual hubo hay observacion observaciones eventos registros ocurrio ocurrieron ocurridas ocurrieron ocurrencia " +
        "se registraron registradas pasó paso pasaron sucedieron sucedio sucedidas llegaron llego recibidas recibidos recibio recibieron recepcion entraron " +
        "hoy ayer entre desde hasta de del en el la las los a y al por para potrero horas hora franja horario " +
        "mostrame muestra mostrar busca buscame buscar dime decime quiero ver listar lista consulta " +
        "me te podes puedes podrias podria saber todas todos alguna algunas una un " +
        "uno dos tres cuatro cinco seis siete ocho nueve diez once doce trece catorce quince dieciseis diecisiete dieciocho diecinueve veinte veintiuno veintidos veintitres " +
        "manana tarde noche mediodia medianoche media cuarto").Split(' ', StringSplitOptions.RemoveEmptyEntries));
    private static readonly JsonSerializerOptions JsonEstricto = new()
    {
        PropertyNameCaseInsensitive = false,
        RespectRequiredConstructorParameters = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };
    private readonly object control = new();
    private readonly Dictionary<string, int> llamadasPorCuenta = [];
    private DateOnly diaLimite;
    private int llamadas;
    private DateTimeOffset bloqueadoHasta;
    private bool enCurso;

    private bool DemoLocal => entorno.IsDevelopment() &&
        string.Equals(Path.GetFileName(config["Siga:DatabasePath"]), "siga-demo-ia.db", StringComparison.OrdinalIgnoreCase) &&
        string.IsNullOrWhiteSpace(config.GetConnectionString("SigaPostgres"));

    private bool DemoOnline => entorno.IsProduction() &&
        config.GetValue<bool>("Siga:Render") &&
        config.GetValue<bool>("Siga:DemoPrivada") &&
        config.GetValue<bool>("Siga:Gemini:DemoOnlineFicticiaConfirmada") &&
        !string.IsNullOrWhiteSpace(config.GetConnectionString("SigaPostgres"));

    public bool Habilitada => (DemoLocal || DemoOnline) &&
        config.GetValue<bool>("Siga:Gemini:DemoHabilitada") &&
        config.GetValue<bool>("Siga:Gemini:NivelGratuitoConfirmado") &&
        !string.IsNullOrWhiteSpace(config["Siga:Gemini:ApiKey"]);

    public EstadoGeminiChat Estado()
    {
        lock (control)
            return new(Habilitada && DateTimeOffset.UtcNow >= bloqueadoHasta, Modelo);
    }

    public static bool EsFotoDemo(string huella) => string.Equals(huella, HuellaFotoDemo, StringComparison.OrdinalIgnoreCase);

    public static bool EsFotoDemo(Fotografia foto) => foto.TipoContenido == "image/png" && foto.Contenido.Length <= 100_000 &&
        EsFotoDemo(Convert.ToHexString(SHA256.HashData(foto.Contenido)));

    public static bool PreguntaDemoPermitida(string pregunta)
    {
        var texto = BusquedaObservacion.Normalizar(pregunta);

        if (texto.Length > 300 || !Regex.IsMatch(texto, @"\bobservaciones?\b") ||
            !Regex.IsMatch(texto, @"\bpotrero [12]\b") || !Regex.IsMatch(texto, @"\b(hoy|ayer)\b") ||
            !Regex.IsMatch(texto, @"^[a-z0-9\s¿?¡!.,:]+$"))
            return false;

        return Regex.Matches(texto, @"[a-z0-9]+").All(m =>
            Vocabulario.Contains(m.Value) || (m.Value.Length <= 2 && int.TryParse(m.Value, out var numero) && numero <= 59));
    }

    private sealed record Propuesta(string Dia, int Desde, int Hasta, string Reloj, int Potrero);

    public async Task<FiltroObservacionesChat?> Interpretar(string cuenta, string pregunta, FiltroObservacionesChat reglas,
        CancellationToken cancelacion)
    {
        if (!PreguntaDemoPermitida(pregunta) || !reglas.RangoSolicitado || !reglas.Valido || reglas.Potrero is null || reglas.Terminos.Length != 0)
            return null;

        var esquema = new
        {
            type = "object",
            properties = new
            {
                dia = new { type = "string", @enum = new[] { "hoy", "ayer" } },
                desde = new { type = "integer", minimum = 0, maximum = 1439 },
                hasta = new { type = "integer", minimum = 1, maximum = 1440 },
                reloj = new { type = "string", @enum = new[] { "ocurrencia", "recepcion" } },
                potrero = new { type = "integer", @enum = new[] { 1, 2 } }
            },
            required = new[] { "dia", "desde", "hasta", "reloj", "potrero" },
            additionalProperties = false
        };
        var prompt = "Interpretá exclusivamente esta consulta ficticia de observaciones. " +
            "Devolvé día hoy/ayer, minutos desde medianoche de inicio y fin (hora local Uruguay, por ejemplo 14:00 = 840), " +
            "reloj ocurrencia si ocurrió o se observó, recepcion si llegó al servidor, y número 1 o 2 del potrero explícito. " +
            "No contestes la pregunta ni inventes registros. Consulta: " + BusquedaObservacion.Normalizar(pregunta);
        var respuesta = await Generar<Propuesta>(cuenta, [new { text = prompt }], esquema, 256, cancelacion);

        if (respuesta is null || respuesta.Dia != reglas.Dia || respuesta.Potrero is not (1 or 2) ||
            reglas.Potrero != "potrero " + respuesta.Potrero || respuesta.Reloj != (reglas.PorRecepcion ? "recepcion" : "ocurrencia") ||
            respuesta.Desde < 0 || respuesta.Hasta > 1440 || respuesta.Desde >= respuesta.Hasta ||
            respuesta.Desde != reglas.Desde || respuesta.Hasta != reglas.Hasta)
            return null;

        return reglas with { Desde = respuesta.Desde, Hasta = respuesta.Hasta, Terminos = [] };
    }

    private sealed record TemaPropuesto(string Tema);

    private static readonly HashSet<string> VocabularioAyuda = new(
        ("hola como donde que cual cuales quien cuando puedo podes podrias puedes podria necesito quiero tengo procedimiento forma manera funciona funcionamiento " +
        "hago hacer debo tengo que explicame explica ensename ayudame ayuda pasos para usar sigo sigue " +
        "le la el los las a al del de con sin en por este esta ese esa mi mis aca aqui actual " +
        "asigno asignar asignacion asignada asignadas planific planificar planifico planificada planificarle " +
        "encargar encargo encomendar encomiendo delegar delego designar poner pongo ponerle indicar indico mandar darle dar crear creo nueva nuevo " +
        "tarea tareas trabajo trabajos operario operarios responsable tecnico administrador agronomia " +
        "cuanto costo costos coste costaron gasto gastos importe importe total dinero precio precios pague pagar " +
        "veo ver consultar consulta muestro mostrame muestrame mostrar dame dime decime saber recuperar " +
        "resumime resumen resumir resumeme panorama balance situacion informacion info estado general informe repaso vision " +
        "potrero potreros campo establecimiento campana campanas cultivo ciclo todo toda todas todos hay " +
        "pendiente pendientes quedan queda falta faltan abiertas cerradas observacion observaciones " +
        "registrar registro registro registrar anotar anotacion problema jornada jornadas ejecucion realizado finalizar finalizada cancelar evaluar evaluacion resultado revision revisiones " +
        "sincronizar sincronizacion sincronizo offline conexion internet reenviar reintentar envio enviar " +
        "mapa ubicacion ubicar coordenadas georreferencia cuenta cuentas usuario usuarios rol roles permiso permisos acceso accesos " +
        "foto fotos imagen imagenes analizar analisis aviso avisos asignadas inicio siga pantalla movil web").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public async Task<string?> InterpretarAyuda(string cuenta, string pregunta, List<string> temas, CancellationToken cancelacion)
    {
        var texto = BusquedaObservacion.Normalizar(pregunta);
        var palabras = Regex.Matches(texto, @"[a-z0-9]+").Select(m => m.Value)
            .Where(p => VocabularioAyuda.Contains(p)).Take(45).ToArray();

        if (palabras.Length < 2 || temas.Count == 0)
            return null;

        var esquema = new
        {
            type = "object",
            properties = new { tema = new { type = "string", @enum = temas.Append("ninguno").ToArray() } },
            required = new[] { "tema" },
            additionalProperties = false
        };
        var prompt = "Clasificá una pregunta ficticia sobre el uso de SIGA. Solo elegí un tema de la lista: " +
            string.Join(", ", temas) + ". Si no corresponde, elegí ninguno. " +
            "Los nombres, números y palabras no genéricas fueron retirados. No inventes instrucciones ni datos. " +
            "Consulta de ayuda: " + string.Join(" ", palabras);
        var respuesta = await Generar<TemaPropuesto>(cuenta, [new { text = prompt }], esquema, 128, cancelacion);

        return respuesta is not null && temas.Contains(respuesta.Tema) ? respuesta.Tema : null;
    }

    public async Task<FotoAnalizadaChat> Analizar(string cuenta, Fotografia foto, CancellationToken cancelacion)
    {
        if (!EsFotoDemo(foto))
            throw new ReglaException("El análisis solo admite la imagen ficticia de demo de SIGA.", 403);

        var original = Convert.ToBase64String(foto.Contenido);
        var esquema = new
        {
            type = "object",
            properties = new
            {
                queSeVe = new { type = "string" },
                limites = new { type = "string" },
                revisar = new { type = "string" }
            },
            required = new[] { "queSeVe", "limites", "revisar" },
            additionalProperties = false
        };
        var prompt = "Esta es una ilustración ficticia de hojas para una demo agrícola. En español, en tres frases breves, " +
            "describí solo rasgos visibles, qué no puede concluirse de la imagen, y qué convendría observar en campo. " +
            "No identifiques enfermedades, plagas o causas como certezas; no recomiendes productos, dosis ni tratamientos. " +
            "No inventes datos sobre el cultivo. Hasta 240 caracteres por campo.";
        var analisis = await Generar<AnalisisVisualChat>(cuenta,
            [new { text = prompt }, new { inlineData = new { mimeType = "image/png", data = original } }],
            esquema, 512, cancelacion);

        if (analisis is not null && !AnalisisPermitido(analisis))
            analisis = null;

        return new(foto.Id, original, analisis, analisis is null
            ? "Análisis de fotos no disponible. Se conserva la imagen original."
            : "Gemini · imagen ficticia. Orientativo: no es un diagnóstico ni una indicación de tratamiento.");
    }

    private static bool AnalisisPermitido(AnalisisVisualChat analisis)
    {
        if (new[] { analisis.QueSeVe, analisis.Limites, analisis.Revisar }
            .Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 400))
            return false;

        var limites = BusquedaObservacion.Normalizar(analisis.Limites);
        var observacion = BusquedaObservacion.Normalizar(analisis.QueSeVe + " " + analisis.Revisar);

        return Regex.IsMatch(limites, @"\b(?:no|sin|insuficiente)\b") &&
            !Regex.IsMatch(observacion, @"\b(?:diagnostic\w*|enfermedad\w*|plaga\w*|patogen\w*|fungicid\w*|pesticid\w*|herbicid\w*|insecticid\w*|aplic\w*|tratamiento\w*|roya|hongo\w*|bacteri\w*|dosis)\b");
    }

    private bool Reservar(string cuenta)
    {
        lock (control)
        {
            var ahora = DateTimeOffset.UtcNow;
            var hoy = DateOnly.FromDateTime(ahora.UtcDateTime);
            if (diaLimite != hoy)
            {
                diaLimite = hoy;
                llamadas = 0;
                llamadasPorCuenta.Clear();
            }

            var usadas = llamadasPorCuenta.GetValueOrDefault(cuenta);

            if (!Habilitada || enCurso || ahora < bloqueadoHasta || llamadas >= 30 || usadas >= 10)
                return false;

            llamadas++;
            llamadasPorCuenta[cuenta] = usadas + 1;
            enCurso = true;
            return true;
        }
    }

    private async Task<T?> Generar<T>(string cuenta, object[] partes, object esquema, int tokens, CancellationToken cancelacion)
        where T : class
    {
        if (!Reservar(cuenta))
            return null;

        try
        {
            using var http = clientes.CreateClient("GeminiDemo");
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, Direccion);
            solicitud.Headers.Add("x-goog-api-key", config["Siga:Gemini:ApiKey"]);
            solicitud.Content = JsonContent.Create(new
            {
                contents = new[] { new { role = "user", parts = partes } },
                generationConfig = new
                {
                    maxOutputTokens = tokens,
                    responseFormat = new { text = new { mimeType = "APPLICATION_JSON", schema = esquema } },
                    thinkingConfig = new { thinkingLevel = "minimal" }
                }
            });

            using var respuesta = await http.SendAsync(solicitud, cancelacion);

            if (!respuesta.IsSuccessStatusCode)
            {
                if (respuesta.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
                {
                    lock (control)
                        bloqueadoHasta = DateTimeOffset.UtcNow.AddHours(24);
                }

                return null;
            }

            using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(cancelacion));
            var candidato = json.RootElement.GetProperty("candidates")[0];

            if (candidato.GetProperty("finishReason").GetString() != "STOP")
                return null;

            var texto = string.Concat(candidato.GetProperty("content").GetProperty("parts").EnumerateArray()
                .Where(p => !p.TryGetProperty("thought", out var idea) || !idea.GetBoolean())
                .Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : ""));

            return JsonSerializer.Deserialize<T>(texto, JsonEstricto);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or
            InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or ArgumentException)
        {
            return null;
        }
        finally
        {
            lock (control)
                enCurso = false;
        }
    }
}
