using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Models;

namespace Siga.Web.Data;

public static class DatosPresentacion
{
    private const string MarcaDemo = "Preparación de la demostración online ficticia";

    public static async Task Inicializar(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var entorno = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();

        if (!entorno.IsProduction() || !db.Database.IsNpgsql() ||
            !config.GetValue<bool>("Siga:Render") || !config.GetValue<bool>("Siga:DemoPrivada"))
            throw new InvalidOperationException("La presentación requiere una demo privada PostgreSQL en Production.");

        await db.Database.MigrateAsync();

        string[] cuentas = ["admin@siga.example", "tecnico@siga.example", "sur@siga.example", "operario@siga.example"];

        if (await db.Empresas.AnyAsync() || await db.Users.AnyAsync())
        {
            if (!await db.CambiosAuditoria.AnyAsync(c => c.Accion == "Datos de ejemplo" && c.Motivo == MarcaDemo) ||
                await db.Users.AnyAsync(u => u.Email != null && u.Email.EndsWith("@siga.demo")))
                throw new InvalidOperationException("La base no corresponde a la demo online de SIGA. Usá un proyecto PostgreSQL vacío.");

            foreach (var correo in cuentas)
            {
                if (!await db.Users.AnyAsync(u => u.Email == correo))
                    throw new InvalidOperationException("Falta una cuenta de presentación. Revisá la base privada existente.");
            }

            return;
        }

        string[] claves =
        [
            config["Siga:DemoAdminPassword"] ?? "",
            config["Siga:DemoTecnicoPassword"] ?? "",
            config["Siga:DemoSurPassword"] ?? "",
            config["Siga:DemoOperarioPassword"] ?? ""
        ];

        if (claves.Any(c => c.Length < 16) || claves.Distinct().Count() != cuentas.Length)
            throw new InvalidOperationException("Configurá cuatro claves privadas distintas de al menos 16 caracteres.");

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

        var admin = await CrearUsuario(cuentas[0], claves[0], true);
        var tecnico = await CrearUsuario(cuentas[1], claves[1]);
        var otro = await CrearUsuario(cuentas[2], claves[2]);
        var operario = await CrearUsuario(cuentas[3], claves[3]);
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
        db.PertenenciasEmpresa.Add(new()
        {
            UsuarioId = operario.Id,
            EmpresaId = norte.Id,
            Rol = RolEmpresa.Operario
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
        db.AsignacionesEstablecimiento.Add(new()
        {
            UsuarioId = operario.Id,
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
            Motivo = MarcaDemo
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
