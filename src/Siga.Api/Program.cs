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

        var app = builder.Build();
        if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();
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
