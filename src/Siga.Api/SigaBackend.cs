using Siga.Api.Repositories;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Controllers;
using Siga.Web.Data;
using Siga.Web.Services;

namespace Siga.Api;

public static class SigaBackend
{
    public static void AddSigaBackend(this IServiceCollection services, string databasePath)
    {
        services.AddAuthentication(options =>
        {
            options.DefaultScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        }).AddIdentityCookies();
        services.AddAuthentication().AddBearerToken(IdentityConstants.BearerScheme, opciones =>
            opciones.BearerTokenExpiration = TimeSpan.FromHours(1));
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Account/Login";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.Cookie.Name = "SIGA.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.SlidingExpiration = true;
        });
        services.AddAuthorization(opciones =>
        {
            opciones.AddPolicy("SesionMovil", politica => politica
                .AddAuthenticationSchemes(IdentityConstants.BearerScheme).RequireAuthenticatedUser());
            opciones.AddPolicy("ConsultarCatalogo", politica => politica
                .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme, IdentityConstants.BearerScheme)
                .RequireAuthenticatedUser());
        });
        services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

        var keyProtection = services.AddDataProtection().SetApplicationName("SIGA").PersistKeysToFileSystem(
            new DirectoryInfo(Path.Combine(Path.GetDirectoryName(databasePath)!, "keys")));

        if (OperatingSystem.IsWindows())
            keyProtection.ProtectKeysWithDpapi();
        services.AddDbContextFactory<ApplicationDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath};Foreign Keys=True"));
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.SignIn.RequireConfirmedAccount = true;
            options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
            options.Lockout.MaxFailedAccessAttempts = 5;
        }).AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager().AddDefaultTokenProviders();
        services.AddScoped<IEmpresasRepository, EmpresasRepository>();
        services.AddScoped<IPotrerosRepository, PotrerosRepository>();
        services.AddScoped<CatalogoService>();
        services.AddScoped<IPotrerosService>(sp => sp.GetRequiredService<CatalogoService>());
        services.AddScoped<IEmpresasService>(sp => sp.GetRequiredService<CatalogoService>());
        services.AddScoped<UsuariosService>();
        services.AddControllersWithViews().AddApplicationPart(typeof(CatalogoController).Assembly);
    }

    public static void UseSigaErrors(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception ex) when (ex is ReglaException or DbUpdateConcurrencyException or DbUpdateException)
            {
                if (context.Response.HasStarted)
                    throw;
                var status = ex is ReglaException r ? r.Estado : 409;
                var message = ex is ReglaException ? ex.Message :
                    "El registro cambió o entra en conflicto con otro dato. Recargá la información y revisá el nombre.";
                context.Response.StatusCode = status;
                await context.Response.WriteAsJsonAsync(new
                {
                    mensaje = message
                });
            }
        });
    }

    public static void MapSigaApi(this WebApplication app)
    {
        app.MapControllers();
        app.MapGet("/api/csrf", (HttpContext context, IAntiforgery antiforgery) =>
            Results.Ok(new
            {
                token = antiforgery.GetAndStoreTokens(context).RequestToken
            })).RequireAuthorization();
    }
}
