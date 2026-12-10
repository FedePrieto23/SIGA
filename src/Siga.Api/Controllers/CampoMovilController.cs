using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Models;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize(Policy = "SesionMovil"), Route("api/movil")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CampoMovilController(CatalogoService catalogo) : ControllerBase
{
    [HttpGet("cuenta")]
    public IActionResult Cuenta() =>
        Ok(new
        {
            id = User.FindFirstValue(ClaimTypes.NameIdentifier),
            correo = User.Identity?.Name
        });

    [HttpGet("campanas/{id:int}/captura")]
    public async Task<IActionResult> Preparar(int id, [FromQuery] int? tareaAbiertaId) =>
        Ok(await catalogo.PrepararCaptura(User, id, tareaAbiertaId));

    [HttpGet("tareas/asignadas")]
    public async Task<IActionResult> TareasAsignadas() => Ok(await catalogo.AvisosTareas(User));

    // Esta ruta usa solo Bearer. El cuaderno web conserva la sesión por cookie y su token CSRF.
    [HttpPost("campanas/{id:int}/observaciones"), RequestSizeLimit(25_000_000)]
    public async Task<IActionResult> Observar(int id, EventoInput input) =>
        Ok(new
        {
            id = await catalogo.GuardarEvento(User, id, null, input)
        });

    [HttpPost("tareas/{id:int}/jornadas")]
    public async Task<IActionResult> Jornada(int id, JornadaInput input) =>
        Ok(new
        {
            id = await catalogo.GuardarJornada(User, id, null, input)
        });

    [HttpGet("tareas/{id:int}/jornadas/pendientes/{operacionId:guid}")]
    public async Task<IActionResult> RevisarJornada(int id, Guid operacionId) =>
        Ok(await catalogo.ConsultarRevisionJornada(User, id, operacionId));

    [HttpPost("tareas/{id:int}/jornadas/reenvio")]
    public async Task<IActionResult> ReenviarJornada(int id, ReenvioJornada input)
    {
        if (input.VersionConfirmada == Guid.Empty)
            return BadRequest(new
            {
                mensaje = "Consultá la versión actual antes de confirmar el reenvío."
            });
        return Ok(new
        {
            id = await catalogo.GuardarJornada(User, id, null, input.Jornada, input.VersionConfirmada)
        });
    }

    public sealed record ReenvioJornada(Guid VersionConfirmada, JornadaInput Jornada);
}
