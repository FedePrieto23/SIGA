using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Data;

namespace Siga.Web.Controllers;

[ApiController, Route("api/movil/sesion")]
public class SesionMovilController(UserManager<ApplicationUser> usuarios,
    SignInManager<ApplicationUser> sesiones, IWebHostEnvironment ambiente) : ControllerBase
{
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Ingresar(Credenciales credenciales)
    {
        if (!ambiente.IsDevelopment() && !Request.IsHttps)
            return BadRequest(new
            {
                mensaje = "Para iniciar sesión se requiere HTTPS."
            });

        var usuario = await usuarios.FindByEmailAsync(credenciales.Email.Trim());

        if (usuario is null)
            return Unauthorized(new
            {
                mensaje = "Revisá el correo y la contraseña."
            });

        var resultado = await sesiones.CheckPasswordSignInAsync(usuario, credenciales.Password, lockoutOnFailure: true);

        if (!resultado.Succeeded || await usuarios.GetTwoFactorEnabledAsync(usuario))
            return Unauthorized(new
            {
                mensaje = "No se pudo iniciar sesión. Revisá el correo y la contraseña."
            });

        var identidad = await sesiones.CreateUserPrincipalAsync(usuario);
        Response.Headers.CacheControl = "no-store";
        return SignIn(identidad, authenticationScheme: IdentityConstants.BearerScheme);
    }

    public sealed record Credenciales(
        [Required, EmailAddress, StringLength(256)] string Email,
        [Required, StringLength(256)] string Password);
}
