using Siga.Web.Data;
using Microsoft.AspNetCore.HttpOverrides;

namespace Siga.Api;

public static class ApiProgram
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        builder.Logging.AddFilter("Yarp.ReverseProxy", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Mvc.ModelBinding", LogLevel.Warning);
        var configuredPath = builder.Configuration["Siga:DatabasePath"] ?? "Data/siga.db";
        var databasePath = Path.GetFullPath(configuredPath, builder.Environment.ContentRootPath);
        var render = builder.Configuration.GetValue<bool>("Siga:Render");
        var postgres = builder.Configuration.GetConnectionString("SigaPostgres");
        if (string.IsNullOrWhiteSpace(postgres))
            Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        if (render && string.IsNullOrWhiteSpace(postgres))
            throw new InvalidOperationException("Render necesita la conexión PostgreSQL.");
        builder.Services.AddSigaBackend(databasePath, postgres, render);

        var origenExpo = builder.Environment.IsDevelopment() ? builder.Configuration["Siga:ExpoWebOrigin"] : null;

        if (!string.IsNullOrWhiteSpace(origenExpo))
            builder.Services.AddCors(opciones => opciones.AddDefaultPolicy(politica => politica
                .WithOrigins(origenExpo).WithMethods("GET", "POST").WithHeaders("Content-Type", "Authorization")));

        if (render)
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
                options.ForwardedHeaders = ForwardedHeaders.XForwardedProto);

        var app = builder.Build();
        // En Render la API recibe peticiones exclusivamente del proxy Web en loopback.
        if (render) app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment() && !render)
            app.UseHttpsRedirection();
        if (!string.IsNullOrWhiteSpace(origenExpo))
            app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseSigaErrors();
        app.UseAntiforgery();
        app.MapSigaApi();
        app.MapGet("/healthz", () => Results.Ok(new { estado = "listo" }));
        // La web crea los usuarios de ejemplo. Solo un proceso debe cargar esos datos.
        await DatosDemostracion.Inicializar(app.Services, demo: false);
        await app.RunAsync();
    }
}
