using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Siga.Api;
using Siga.Web.Data;
using Siga.Web.Services;

public static class GeminiPruebas
{
    public static async Task Servidor(string[] args)
    {
        var online = args.Contains("--pruebas-gemini-online");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args.Where(a => a != "--pruebas-gemini-online").ToArray(),
            EnvironmentName = online ? "Production" : "Development"
        });
        var ruta = Path.GetFullPath(builder.Configuration["Siga:DatabasePath"]!);
        var postgres = online ? builder.Configuration.GetConnectionString("SigaPostgres") : null;

        if (online)
        {
            var conexion = new NpgsqlConnectionStringBuilder(postgres);

            if (conexion.Host != "127.0.0.1" || conexion.Database?.StartsWith("siga_prueba_") != true ||
                conexion.SslMode != SslMode.VerifyFull)
                throw new InvalidOperationException("El ensayo online requiere PostgreSQL local de prueba con TLS verificado.");
        }
        else if (Path.GetFileName(ruta) != "siga-demo-ia.db" || !ruta.StartsWith(Path.GetTempPath(), StringComparison.Ordinal) ||
            Path.GetDirectoryName(ruta) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar))
        {
            throw new InvalidOperationException("La API de pruebas requiere una base temporal de demo IA.");
        }

        var modo = builder.Configuration["Siga:PruebasGemini"] ?? "normal";
        var claveEnsayo = builder.Configuration["Siga:PruebasGeminiToken"] ?? Guid.NewGuid().ToString("N");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Siga:Gemini:DemoHabilitada"] = (modo != "desactivada").ToString(),
            ["Siga:Gemini:NivelGratuitoConfirmado"] = (modo != "sin-confirmacion").ToString(),
            ["Siga:Gemini:ApiKey"] = modo == "sin-clave" ? "" : claveEnsayo,
            ["ConnectionStrings:SigaPostgres"] = postgres ?? "",
            ["Siga:Render"] = (online && modo != "sin-render").ToString(),
            ["Siga:DemoPrivada"] = (online && modo != "sin-demo-privada").ToString(),
            ["Siga:Gemini:DemoOnlineFicticiaConfirmada"] = (online && modo != "sin-demo-online").ToString()
        });
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Mvc.ModelBinding", LogLevel.Warning);
        builder.Logging.AddFilter("Yarp.ReverseProxy", LogLevel.Warning);
        builder.Services.AddSigaBackend(ruta, postgres, render: online);
        if (online)
            builder.Services.Configure<ForwardedHeadersOptions>(o => o.ForwardedHeaders = ForwardedHeaders.XForwardedProto);
        var origen = builder.Configuration["Siga:ExpoWebOrigin"]!;
        builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origen)
            .WithMethods("GET", "POST").WithHeaders("Content-Type", "Authorization")));
        var transporte = new TransporteFicticio(modo, claveEnsayo);
        builder.Services.AddHttpClient("GeminiDemo").ConfigurePrimaryHttpMessageHandler(() => transporte);

        var app = builder.Build();
        if (online)
            app.UseForwardedHeaders();

        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseSigaErrors();
        app.UseAntiforgery();
        app.MapSigaApi();
        app.MapGet("/healthz", () => Results.Ok(new { estado = "listo" }));
        app.MapGet("/__pruebas/llamadas", () => Results.Ok(new { llamadas = transporte.Llamadas, fotos = transporte.Fotos, validas = transporte.Validas }));
        await DatosDemostracion.Inicializar(app.Services, demo: false);
        await app.RunAsync();
    }

    private sealed class TransporteFicticio(string modo, string claveEnsayo) : HttpMessageHandler
    {
        public int Llamadas;
        public int Fotos;
        public int Validas;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;

            if (request.RequestUri?.AbsoluteUri != $"https://generativelanguage.googleapis.com/v1beta/models/{GeminiDemoService.Modelo}:generateContent" ||
                request.Method != HttpMethod.Post || request.Headers.GetValues("x-goog-api-key").Single() != claveEnsayo)
                return new(HttpStatusCode.BadRequest);

            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            var partes = json.RootElement.GetProperty("contents")[0].GetProperty("parts");
            var prompt = partes[0].GetProperty("text").GetString()!;

            if (json.RootElement.TryGetProperty("tools", out _) || json.RootElement.TryGetProperty("systemInstruction", out _) ||
                !json.RootElement.GetProperty("generationConfig").TryGetProperty("responseFormat", out _))
                return new(HttpStatusCode.BadRequest);

            object respuesta;

            if (partes.GetArrayLength() == 2)
            {
                Fotos++;
                var imagen = partes[1].GetProperty("inlineData");
                var bytes = Convert.FromBase64String(imagen.GetProperty("data").GetString()!);

                if (imagen.GetProperty("mimeType").GetString() != "image/png" ||
                    !GeminiDemoService.EsFotoDemo(Convert.ToHexString(SHA256.HashData(bytes))) ||
                    !prompt.StartsWith("Esta es una ilustración ficticia"))
                    return new(HttpStatusCode.BadRequest);

                respuesta = new
                {
                    queSeVe = modo == "vision-invalida" ? "Diagnóstico confirmado de roya, aplicar fungicida." : "SIMULADO: hojas verdes con puntos marrones.",
                    limites = "SIMULADO: no se puede identificar una causa ni una enfermedad.",
                    revisar = "SIMULADO: revisar el aspecto de otras hojas y el entorno."
                };
            }
            else if (prompt.Contains("Consulta de ayuda: "))
            {
                var pregunta = prompt.Split("Consulta de ayuda: ", 2).Last();
                var opciones = json.RootElement.GetProperty("generationConfig").GetProperty("responseFormat")
                    .GetProperty("text").GetProperty("schema").GetProperty("properties").GetProperty("tema").GetProperty("enum");

                if (partes.GetArrayLength() != 1 || pregunta.Any(char.IsDigit) ||
                    pregunta.Contains("privado", StringComparison.OrdinalIgnoreCase) ||
                    pregunta.Contains("secretisimo", StringComparison.OrdinalIgnoreCase))
                    return new(HttpStatusCode.BadRequest);

                respuesta = new { tema = modo == "invalida" ? "fuera_de_guia" : opciones[0].GetString() };
            }
            else
            {
                var pregunta = prompt.Split("Consulta: ", 2).Last();

                if (partes.GetArrayLength() != 1 || !GeminiDemoService.PreguntaDemoPermitida(pregunta) ||
                    prompt.Contains("PRIVADO", StringComparison.OrdinalIgnoreCase))
                    return new(HttpStatusCode.BadRequest);

                respuesta = new
                {
                    dia = pregunta.Contains("ayer") ? "ayer" : "hoy",
                    desde = pregunta.Contains("entre las 8 y las 9") ? 480 : 840,
                    hasta = pregunta.Contains("entre las 8 y las 9") ? 540 : 960,
                    reloj = pregunta.Contains("llegaron") || pregunta.Contains("recibidas") ? "recepcion" : "ocurrencia",
                    potrero = modo == "invalida" ? 999 : pregunta.Contains("potrero 2") ? 2 : 1
                };
            }

            Validas++;

            if (modo == "cuota")
                return new(HttpStatusCode.TooManyRequests);
            if (modo == "falla")
                throw new HttpRequestException("Caída simulada sin datos de consulta.");
            if (modo == "malformada")
                return Respuesta("{");

            return Respuesta(JsonSerializer.Serialize(respuesta));
        }

        private static HttpResponseMessage Respuesta(string texto) => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = texto } } } } }
            })
        };
    }
}
