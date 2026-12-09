using Siga.Web.Data;

namespace Siga.Api;

public static class ApiProgram
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var configuredPath = builder.Configuration["Siga:DatabasePath"] ?? "Data/siga.db";
        var databasePath = Path.GetFullPath(configuredPath, builder.Environment.ContentRootPath);
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        builder.Services.AddSigaBackend(databasePath);

        var origenExpo = builder.Environment.IsDevelopment() ? builder.Configuration["Siga:ExpoWebOrigin"] : null;

        if (!string.IsNullOrWhiteSpace(origenExpo))
            builder.Services.AddCors(opciones => opciones.AddDefaultPolicy(politica => politica
                .WithOrigins(origenExpo).WithMethods("GET", "POST").WithHeaders("Content-Type", "Authorization")));

        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
            app.UseHttpsRedirection();
        if (!string.IsNullOrWhiteSpace(origenExpo))
            app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseSigaErrors();
        app.UseAntiforgery();
        app.MapSigaApi();
        // La web crea los usuarios de ejemplo. Solo un proceso debe cargar esos datos.
        await DatosDemostracion.Inicializar(app.Services, demo: false);
        await app.RunAsync();
    }
}
