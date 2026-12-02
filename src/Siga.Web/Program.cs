using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Components;
using Siga.Web.Components.Account;
using Siga.Web.Data;
using Siga.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
builder.Services.AddAuthentication(options => {
    options.DefaultScheme = IdentityConstants.ApplicationScheme;
    options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
}).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options => {
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "SIGA.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.SlidingExpiration = true;
});
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

var configuredPath = builder.Configuration["Siga:DatabasePath"] ?? "Data/siga.db";
var databasePath = Path.GetFullPath(configuredPath, builder.Environment.ContentRootPath);
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
if(builder.Configuration["respaldo"] is string archivoRespaldo){RespaldoLocal.Crear(databasePath,Path.GetFullPath(archivoRespaldo));Console.WriteLine("Respaldo creado y verificado. Fotos conservadas: "+RespaldoLocal.Verificar(Path.GetFullPath(archivoRespaldo)));return;}
if(builder.Configuration["verificarRespaldo"] is string archivoRevision){Console.WriteLine("Respaldo íntegro. Fotos originales verificadas: "+RespaldoLocal.Verificar(Path.GetFullPath(archivoRevision)));return;}
var keyProtection = builder.Services.AddDataProtection().PersistKeysToFileSystem(
    new DirectoryInfo(Path.Combine(Path.GetDirectoryName(databasePath)!, "keys")));
if (OperatingSystem.IsWindows()) keyProtection.ProtectKeysWithDpapi();
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath};Foreign Keys=True"));
builder.Services.AddIdentityCore<ApplicationUser>(options => {
    options.SignIn.RequireConfirmedAccount = true;
    options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager().AddDefaultTokenProviders();
builder.Services.AddScoped<CatalogoService>();
builder.Services.AddScoped<UsuariosService>();
builder.Services.AddControllersWithViews();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
if (!app.Environment.IsDevelopment()) {
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) => {
    try { await next(context); }
    catch (Exception ex) when (ex is ReglaException or DbUpdateConcurrencyException or DbUpdateException) {
        if (context.Response.HasStarted) throw;
        var status = ex is ReglaException r ? r.Estado : 409;
        var message = ex is ReglaException ? ex.Message :
            "El registro cambió o entra en conflicto con otro dato. Recargá la información y revisá el nombre.";
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { mensaje = message });
    }
});
app.UseAntiforgery();
app.MapStaticAssets();
app.MapControllers();
app.MapGet("/api/csrf", (HttpContext context, IAntiforgery antiforgery) =>
    Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken })).RequireAuthorization();
app.MapPost("/Account/Logout", async (HttpContext context, IAntiforgery antiforgery) => {
    await antiforgery.ValidateRequestAsync(context);
    await context.SignOutAsync(IdentityConstants.ApplicationScheme);
    return Results.LocalRedirect("/Account/Login");
}).RequireAuthorization();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await DatosDemostracion.Inicializar(app.Services,
    app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Siga:DemoData"));
app.Run();
public partial class Program { }
