using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize(Policy = "ConsultarCatalogo"), Route("api/chat")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ChatController(CatalogoService catalogo) : ControllerBase
{
    [HttpGet("potreros")]
    public async Task<IActionResult> Potreros() => Ok(await catalogo.PotrerosChat(User));

    [HttpGet("consulta")]
    public async Task<IActionResult> Consulta([FromQuery] string pregunta, [FromQuery] int? potreroId, [FromQuery] int? campanaId)
        => Ok(await catalogo.ConsultarChat(User, pregunta, potreroId, campanaId));
}
