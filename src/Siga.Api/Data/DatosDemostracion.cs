using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Models;

namespace Siga.Web.Data;

public static class DatosDemostracion
{
    public static async Task Inicializar(IServiceProvider services, bool demo, bool permitirPrivadaExistente = false)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        if (!demo)
            return;

        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var privada = config.GetValue<bool>("Siga:DemoPrivada");

        if (await db.Empresas.AnyAsync() || (privada && await db.Users.AnyAsync()))
        {
            if (privada && !permitirPrivadaExistente)
                throw new InvalidOperationException("La demo privada se prepara solamente en una base nueva.");
            if (privada)
            {
                var gestor = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

                foreach (var correo in new[] { "admin@siga.demo", "tecnico@siga.demo", "sur@siga.demo" })
                {
                    var usuario = await gestor.FindByEmailAsync(correo);

                    if (usuario is not null && await gestor.CheckPasswordAsync(usuario, "Siga.Demo2026!"))
                        throw new InvalidOperationException("La base contiene una clave de demostración conocida. Usá una base privada.");
                }
            }

            return;
        }

        string[] claves = privada
            ? [config["Siga:DemoAdminPassword"] ?? "", config["Siga:DemoTecnicoPassword"] ?? "", config["Siga:DemoSurPassword"] ?? ""]
            : ["Siga.Demo2026!", "Siga.Demo2026!", "Siga.Demo2026!"];

        if (privada && (claves.Any(c => c.Length < 16 || c == "Siga.Demo2026!") || claves.Distinct().Count() != 3))
            throw new InvalidOperationException("Configurá tres claves privadas distintas de al menos 16 caracteres.");

        await using var tx = await db.Database.BeginTransactionAsync();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        async Task<ApplicationUser> CrearUsuario(string email, string clave, bool plataforma = false)
        {
            var existente = await users.FindByEmailAsync(email);

            if (existente is not null)
                return existente;

            var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, AdministradorPlataforma = plataforma };
            var resultado = await users.CreateAsync(u, clave);

            if (!resultado.Succeeded)
                throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(e => e.Description)));

            return u;
        }

        var admin = await CrearUsuario("admin@siga.demo", claves[0], true);
        var tecnico = await CrearUsuario("tecnico@siga.demo", claves[1]);
        var otro = await CrearUsuario("sur@siga.demo", claves[2]);
        var norte = new Empresa { Nombre = "Agro Norte · ejemplo" };
        var sur = new Empresa { Nombre = "Agro Sur · ejemplo" };
        db.Empresas.AddRange(norte, sur);
        await db.SaveChangesAsync();
        db.PertenenciasEmpresa.AddRange(
            new()
            {
                UsuarioId = admin.Id,
                EmpresaId = norte.Id,
                Rol = RolEmpresa.Administrador
            },
            new()
            {
                UsuarioId = tecnico.Id,
                EmpresaId = norte.Id,
                Rol = RolEmpresa.Agronomo
            },
            new()
            {
                UsuarioId = otro.Id,
                EmpresaId = sur.Id,
                Rol = RolEmpresa.Administrador
            });
        var campo = new Establecimiento
        {
            EmpresaId = norte.Id,
            Nombre = "La Esperanza",
            NombreNormalizado = "LA ESPERANZA",
            Ubicacion = "Soriano, Uruguay",
            Responsable = "Responsable de ejemplo",
            SuperficieHectareas = 420
        };
        var segundo = new Establecimiento
        {
            EmpresaId = norte.Id,
            Nombre = "El Ombú",
            NombreNormalizado = "EL OMBÚ",
            Ubicacion = "Colonia, Uruguay",
            Responsable = "Responsable de ejemplo",
            SuperficieHectareas = 185
        };
        var privado = new Establecimiento
        {
            EmpresaId = sur.Id,
            Nombre = "Campo del Sur",
            NombreNormalizado = "CAMPO DEL SUR",
            Ubicacion = "San José, Uruguay",
            Responsable = "Responsable de ejemplo",
            SuperficieHectareas = 210
        };
        db.Establecimientos.AddRange(campo, segundo, privado);
        await db.SaveChangesAsync();
        db.AsignacionesEstablecimiento.Add(new()
        {
            UsuarioId = tecnico.Id,
            EstablecimientoId = campo.Id
        });
        db.Potreros.AddRange(
            new()
            {
                EstablecimientoId = campo.Id,
                Nombre = "Potrero 1",
                NombreNormalizado = "POTRERO 1",
                SuperficieHectareas = 64.5m,
                ReferenciaLimites = "Camino al norte; alambrado perimetral al sur.",
                Latitud = -33.248,
                Longitud = -57.962
            },
            new()
            {
                EstablecimientoId = campo.Id,
                Nombre = "Potrero 2",
                NombreNormalizado = "POTRERO 2",
                SuperficieHectareas = 38.2m,
                ReferenciaLimites = "Lindero al camino de acceso y al arroyo."
            });
        db.CambiosAuditoria.Add(new()
        {
            EmpresaId = norte.Id,
            Entidad = "Empresa",
            RegistroId = norte.Id,
            Accion = "Datos de ejemplo",
            UsuarioId = admin.Id,
            Usuario = admin.Email!,
            DespuesJson = "{\"DatosDemostracion\":true}",
            Motivo = "Preparación de la demostración local"
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
