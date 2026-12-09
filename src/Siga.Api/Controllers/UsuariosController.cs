using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken, Route("api/empresas/{empresa:int}/usuarios")]
public class UsuariosController(UsuariosService usuarios) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> Miembros(int empresa) => Ok(await usuarios.Miembros(User, empresa));

    [HttpPost]
    public async Task<IActionResult> Guardar(int empresa, MiembroInput input)
    {
        await usuarios.Guardar(User, empresa, input);
        return NoContent();
    }
}
