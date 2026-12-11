using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize(Policy = "ConsultarCatalogo"), Route("api/chat")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ChatController(CatalogoService catalogo, IAntiforgery antiforgery) : ControllerBase
{
    [HttpGet("potreros")]
    public async Task<IActionResult> Potreros() => Ok(await catalogo.PotrerosChat(User));

    [HttpGet("consulta")]
    public IActionResult ConsultaPorUrl() => StatusCode(StatusCodes.Status405MethodNotAllowed);

    [HttpPost("consulta"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Consulta([FromBody] ConsultaChatInput consulta)
    {
        var bearer = await HttpContext.AuthenticateAsync(IdentityConstants.BearerScheme);

        if (bearer.Succeeded && bearer.Principal is not null)
            return Ok(await catalogo.ConsultarChat(bearer.Principal, consulta));

        try
        {
            await antiforgery.ValidateRequestAsync(HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return BadRequest(new
            {
                mensaje = "La consulta necesita una sesión web válida."
            });
        }

        return Ok(await catalogo.ConsultarChat(User, consulta));
    }
}
