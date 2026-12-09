using Siga.Web.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Siga.Api;
using Yarp.ReverseProxy.Configuration;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Siga.Web.Components;
using Siga.Web.Components.Account;
using Siga.Web.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
var configuredPath = builder.Configuration["Siga:DatabasePath"] ?? "Data/siga.db";
var databasePath = Path.GetFullPath(configuredPath, builder.Environment.ContentRootPath);
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
if (builder.Configuration["respaldo"] is string archivoRespaldo) { RespaldoLocal.Crear(databasePath, Path.GetFullPath(archivoRespaldo)); Console.WriteLine("Respaldo creado y verificado. Fotos conservadas: " + RespaldoLocal.Verificar(Path.GetFullPath(archivoRespaldo))); return; }
if (builder.Configuration["verificarRespaldo"] is string archivoRevision) { Console.WriteLine("Respaldo íntegro. Fotos originales verificadas: " + RespaldoLocal.Verificar(Path.GetFullPath(archivoRevision))); return; }
builder.Services.AddSigaBackend(databasePath);
var apiUrl = builder.Configuration["Siga:ApiUrl"];
builder.Services.AddScoped<DirectorioClient>();
builder.Services.AddHttpClient("Siga.Api", http =>
{
    if (!string.IsNullOrWhiteSpace(apiUrl))
        http.BaseAddress = new Uri(apiUrl.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(10);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false });
if (!string.IsNullOrWhiteSpace(apiUrl))
{
    builder.Services.AddReverseProxy().LoadFromMemory(
        [new RouteConfig { RouteId = "siga-api", ClusterId = "siga", Match = new RouteMatch { Path = "/api/{**rest}" } }],
        [new ClusterConfig { ClusterId = "siga", Destinations = new Dictionary<string, DestinationConfig>
            { ["api"] = new() { Address = apiUrl } } }]);
}

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseAuthentication();
app.UseAuthorization();
app.UseSigaErrors();
app.UseAntiforgery();
app.MapStaticAssets();
if (string.IsNullOrWhiteSpace(apiUrl))
    app.MapSigaApi();
else
    app.MapReverseProxy();
app.MapPost("/Account/Logout", async (HttpContext context, IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(context);
    await context.SignOutAsync(IdentityConstants.ApplicationScheme);
    return Results.LocalRedirect("/Account/Login");
}).RequireAuthorization();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await DatosDemostracion.Inicializar(app.Services,
    app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Siga:DemoData"));
app.Run();
public partial class Program
{
}
