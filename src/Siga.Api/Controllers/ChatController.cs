using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize(Policy = "ConsultarCatalogo"), Route("api/chat")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ChatController(CatalogoService catalogo, IAntiforgery antiforgery, GeminiDemoService gemini) : ControllerBase
{
    [HttpGet("potreros")]
    public async Task<IActionResult> Potreros() => Ok(await catalogo.PotrerosChat(User));

    [HttpGet("estado")]
    public IActionResult Estado() => Ok(gemini.Estado());

    [HttpGet("observaciones/{campana:int}/{id:int}")]
    public async Task<IActionResult> Observacion(int campana, int id) => Ok(await catalogo.ObservacionChat(User, campana, id));

    [HttpGet("campanas/{id:int}")]
    public async Task<IActionResult> Campana(int id) => Ok(await catalogo.CampanaChat(User, id));

    [HttpGet("tareas/{campana:int}/{id:int}")]
    public async Task<IActionResult> Tarea(int campana, int id) => Ok(await catalogo.TareaChat(User, campana, id));

    [HttpGet("consulta")]
    public IActionResult ConsultaPorUrl() => StatusCode(StatusCodes.Status405MethodNotAllowed);

    [HttpPost("consulta"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Consulta([FromBody] ConsultaChatInput consulta, CancellationToken cancelacion)
    {
        var actor = await ActorPost();
        if (actor is null)
            return SesionInvalida();

        return Ok(await catalogo.ConsultarChat(actor, consulta, gemini, cancelacion));
    }

    [HttpPost("fotos/{id:int}/analizar"), RequestSizeLimit(1024)]
    public async Task<IActionResult> AnalizarFoto(int id, CancellationToken cancelacion)
    {
        var actor = await ActorPost();
        if (actor is null)
            return SesionInvalida();

        var foto = await catalogo.Foto(actor, id);
        var cuenta = actor.FindFirstValue(ClaimTypes.NameIdentifier)!;

        return Ok(await gemini.Analizar(cuenta, foto, cancelacion));
    }

    private async Task<ClaimsPrincipal?> ActorPost()
    {
        var bearer = await HttpContext.AuthenticateAsync(IdentityConstants.BearerScheme);

        if (bearer.Succeeded && bearer.Principal is not null)
            return bearer.Principal;

        try
        {
            await antiforgery.ValidateRequestAsync(HttpContext);

            return User;
        }
        catch (AntiforgeryValidationException)
        {
            return null;
        }
    }

    private IActionResult SesionInvalida() => BadRequest(new
    {
        mensaje = "La consulta necesita una sesión web válida."
    });
}
