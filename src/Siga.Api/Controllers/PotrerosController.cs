using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Models;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken, Route("api")]
public class PotrerosController(IPotrerosService potreros) : ControllerBase
{
    [Authorize(Policy = "ConsultarCatalogo")]
    [HttpGet("establecimientos/{id:int}/ficha")]
    public async Task<IActionResult> FichaEstablecimiento(int id) =>
        Ok(await potreros.FichaEstablecimiento(User, id));

    [HttpGet("establecimientos/{establecimientoId:int}/potreros")]
    public async Task<IActionResult> Listar(int establecimientoId) =>
        Ok(await potreros.Potreros(User, establecimientoId));

    [HttpGet("potreros/{id:int}")]
    public async Task<IActionResult> Obtener(int id) => Ok(await potreros.Potrero(User, id));

    [HttpPost("establecimientos/{establecimientoId:int}/potreros")]
    public async Task<IActionResult> Crear(int establecimientoId, PotreroInput input)
    {
        var id = await potreros.GuardarPotrero(User, establecimientoId, null, input);

        return Created($"/api/establecimientos/{establecimientoId}/potreros", new
        {
            id
        });
    }

    [HttpPut("establecimientos/{establecimientoId:int}/potreros/{id:int}")]
    public async Task<IActionResult> Actualizar(int establecimientoId, int id, PotreroInput input)
    {
        await potreros.GuardarPotrero(User, establecimientoId, id, input);
        return NoContent();
    }
}
