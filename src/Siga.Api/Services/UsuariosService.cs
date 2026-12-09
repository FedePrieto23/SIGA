using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record MiembroVista(string UsuarioId, string Email, RolEmpresa Rol, bool Activa, Guid Version, List<int> Establecimientos);
public class MiembroInput
{
    [Required(ErrorMessage = "Completá este dato."), EmailAddress(ErrorMessage = "Ingresá un correo válido."), StringLength(150, ErrorMessage = "Revisá la longitud del texto.")] public string Email { get; set; } = "";
    public string ClaveInicial { get; set; } = "";
    public RolEmpresa Rol { get; set; } = RolEmpresa.Operario;
    public bool Activa { get; set; } = true;
    public Guid Version
    {
        get; set;
    }
    public List<int> Establecimientos { get; set; } = [];
    [Required(ErrorMessage = "Completá este dato."), StringLength(300, MinimumLength = 5, ErrorMessage = "Revisá la longitud del texto.")] public string Motivo { get; set; } = "";
}
public class UsuariosService(ApplicationDbContext db, UserManager<ApplicationUser> usuarios, CatalogoService catalogo)
{
    private async Task Autorizar(ClaimsPrincipal actor, int empresa)
    {
        if (!(await catalogo.Empresa(actor, empresa)).PuedeEditar)
            throw new ReglaException("La administración de accesos corresponde al administrador de empresa.", 403);
    }

    public async Task<List<MiembroVista>> Miembros(ClaimsPrincipal actor, int empresa)
    {
        await Autorizar(actor, empresa);
        var lista = await db.PertenenciasEmpresa.AsNoTracking().Include(m => m.Usuario).Where(m => m.EmpresaId == empresa).ToListAsync();
        var asignaciones = await db.AsignacionesEstablecimiento.Where(a => a.Establecimiento.EmpresaId == empresa).ToListAsync();
        return lista.Select(m => new MiembroVista(m.UsuarioId, m.Usuario.Email ?? "", m.Rol, m.Activa, m.Version, asignaciones.Where(a => a.UsuarioId == m.UsuarioId).Select(a => a.EstablecimientoId).ToList())).ToList();
    }

    public async Task Guardar(ClaimsPrincipal actor, int empresa, MiembroInput input)
    {
        try
        {
            await GuardarInterno(actor, empresa, input);
        }
        finally { db.ChangeTracker.Clear(); }
    }

    private async Task GuardarInterno(ClaimsPrincipal actor, int empresa, MiembroInput input)
    {
        var errores = new List<ValidationResult>();

        if (!Validator.TryValidateObject(input, new(input), errores, true))
            throw new ReglaException(string.Join(" ", errores.Select(e => e.ErrorMessage)));
        await Autorizar(actor, empresa);
        if (!Enum.IsDefined(input.Rol))
            throw new ReglaException("Rol inválido.");
        if (input.Motivo.Trim().Length < 5)
            throw new ReglaException("Explicá el motivo del cambio de accesos.");
        var campos = input.Establecimientos?.Distinct().ToList() ?? [];

        if (campos.Count != await db.Establecimientos.CountAsync(e => e.EmpresaId == empresa && campos.Contains(e.Id)))
            throw new ReglaException("Todos los establecimientos asignados deben ser de esta empresa.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await usuarios.FindByEmailAsync(input.Email.Trim());

        if (user is null)
        {
            if (input.ClaveInicial.Length < 10 || input.ClaveInicial.Length > 100)
                throw new ReglaException("Para una cuenta nueva ingresá una clave inicial de entre 10 y 100 caracteres.");
            user = new()
            {
                UserName = input.Email.Trim(),
                Email = input.Email.Trim(),
                EmailConfirmed = true
            };
            var resultado = await usuarios.CreateAsync(user, input.ClaveInicial);
            if (!resultado.Succeeded)
                throw new ReglaException(string.Join(" ", resultado.Errors.Select(e => e.Description)));
        }
        else if (!string.IsNullOrEmpty(input.ClaveInicial))
            throw new ReglaException("La cuenta ya existe. Dejá vacía la clave inicial; no se cambia su contraseña desde accesos.");
        var miembro = await db.PertenenciasEmpresa.SingleOrDefaultAsync(m => m.EmpresaId == empresa && m.UsuarioId == user.Id);
        var antes = miembro is null ? null : JsonSerializer.Serialize(new
        {
            miembro.UsuarioId,
            miembro.Rol,
            miembro.Activa,
            Establecimientos = await db.AsignacionesEstablecimiento.Where(a => a.UsuarioId == user.Id && a.Establecimiento.EmpresaId == empresa).Select(a => a.EstablecimientoId).ToListAsync()
        });

        if (miembro is not null)
        {
            if (miembro.Version != input.Version)
                throw new ReglaException("Los permisos cambiaron. Recargá antes de guardar.", 409);
            if (miembro.Activa && miembro.Rol == RolEmpresa.Administrador && (!input.Activa || input.Rol != RolEmpresa.Administrador) &&
                await db.PertenenciasEmpresa.CountAsync(m => m.EmpresaId == empresa && m.Activa && m.Rol == RolEmpresa.Administrador) <= 1)
                throw new ReglaException("La empresa debe conservar al menos un administrador activo.");
        }
        else
        {
            miembro = new()
            {
                EmpresaId = empresa,
                UsuarioId = user.Id
            };
            db.PertenenciasEmpresa.Add(miembro);
        }
        miembro.Rol = input.Rol;
        miembro.Activa = input.Activa;
        miembro.Version = Guid.NewGuid();
        var actuales = await db.AsignacionesEstablecimiento.Where(a => a.UsuarioId == user.Id && a.Establecimiento.EmpresaId == empresa).ToListAsync();
        db.AsignacionesEstablecimiento.RemoveRange(actuales.Where(a => !campos.Contains(a.EstablecimientoId)));
        foreach (var id in campos.Where(id => !actuales.Any(a => a.EstablecimientoId == id)))
            db.AsignacionesEstablecimiento.Add(new()
            {
                UsuarioId = user.Id,
                EstablecimientoId = id
            });
        db.CambiosAuditoria.Add(new()
        {
            EmpresaId = empresa,
            Entidad = "Acceso de usuario",
            RegistroId = empresa,
            Accion = "Permisos actualizados",
            UsuarioId = actor.FindFirstValue(ClaimTypes.NameIdentifier)!,
            Usuario = actor.Identity!.Name!,
            AntesJson = antes,
            DespuesJson = JsonSerializer.Serialize(new
            {
                Email = user.Email,
                miembro.Rol,
                miembro.Activa,
                Establecimientos = campos
            }),
            Motivo = input.Motivo.Trim()
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        db.ChangeTracker.Clear();
    }
}
