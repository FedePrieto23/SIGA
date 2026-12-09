using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Services;
namespace Siga.Web.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken, Route("api")]
public class MapaController(CatalogoService catalogo) : ControllerBase
{
    [HttpGet("mapa")]
    public async Task<IActionResult> Mapa()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await catalogo.Mapa(User));
    }

    [HttpGet("mapa/establecimientos")]
    public async Task<IActionResult> Establecimientos()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await catalogo.PuntosEstablecimientos(User));
    }

    [HttpPut("potreros/{id:int}/ubicacion")]
    public async Task<IActionResult> Ubicacion(int id, PuntoPotreroInput input)
    {
        await catalogo.GuardarPuntoPotrero(User, id, input);
        return NoContent();
    }

    [HttpPost("potreros/{id:int}/limites")]
    public async Task<IActionResult> Limites(int id, LimitesInput input)
    {
        await catalogo.GuardarLimites(User, id, input);
        return NoContent();
    }
}
