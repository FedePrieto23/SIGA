using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Models;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken, Route("api")]
public class CuadernoController(CatalogoService catalogo) : ControllerBase
{
    [HttpGet("campanas/{id:int}/cuaderno")]
    public async Task<IActionResult> Cuaderno(int id) => Ok(await catalogo.Cuaderno(User, id));

    [HttpPost("campanas/{id:int}/eventos"), RequestSizeLimit(25_000_000)]
    public async Task<IActionResult> Evento(int id, EventoInput input) => Ok(new { id = await catalogo.GuardarEvento(User, id, null, input) });

    [HttpPut("campanas/{campana:int}/eventos/{id:int}"), RequestSizeLimit(25_000_000)]
    public async Task<IActionResult> Evento(int campana, int id, EventoInput input) => Ok(new { id = await catalogo.GuardarEvento(User, campana, id, input) });

    [HttpPost("eventos/{id:int}/estado")]
    public async Task<IActionResult> EventoEstado(int id, EstadoInput input)
    {
        await catalogo.EstadoEvento(User, id, input);
        return NoContent();
    }

    [HttpGet("fotos/{id:int}")]
    public async Task<IActionResult> Foto(int id)
    {
        var f = await catalogo.Foto(User, id);
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(f.Contenido, f.TipoContenido);
    }

    [HttpPost("campanas/{id:int}/tareas")]
    public async Task<IActionResult> Tarea(int id, TareaInput input) => Ok(new { id = await catalogo.GuardarTarea(User, id, null, input) });

    [HttpPut("campanas/{campana:int}/tareas/{id:int}")]
    public async Task<IActionResult> Tarea(int campana, int id, TareaInput input) => Ok(new { id = await catalogo.GuardarTarea(User, campana, id, input) });

    [HttpPost("tareas/{id:int}/estado")]
    public async Task<IActionResult> TareaEstado(int id, TareaEstadoInput input)
    {
        await catalogo.EstadoTarea(User, id, input);
        return NoContent();
    }

    [HttpPost("tareas/{id:int}/jornadas")]
    public async Task<IActionResult> Jornada(int id, JornadaInput input) => Ok(new { id = await catalogo.GuardarJornada(User, id, null, input) });

    [HttpPut("tareas/{tarea:int}/jornadas/{id:int}")]
    public async Task<IActionResult> Jornada(int tarea, int id, JornadaInput input) => Ok(new { id = await catalogo.GuardarJornada(User, tarea, id, input) });

    [HttpPost("tareas/{id:int}/evaluaciones")]
    public async Task<IActionResult> Evaluacion(int id, EvaluacionInput input) => Ok(new { id = await catalogo.GuardarEvaluacion(User, id, null, input) });

    [HttpPut("tareas/{tarea:int}/evaluaciones/{id:int}")]
    public async Task<IActionResult> Evaluacion(int tarea, int id, EvaluacionInput input) => Ok(new { id = await catalogo.GuardarEvaluacion(User, tarea, id, input) });

    [HttpPost("registros/{entidad}/{id:int}/inactivar")]
    public async Task<IActionResult> Inactivar(string entidad, int id, EstadoInput input)
    {
        await catalogo.InactivarRegistro(User, entidad, id, input);
        return NoContent();
    }

    [HttpGet("campo")]
    public async Task<IActionResult> Campo()
    {
        List<object> campos = [];

        foreach (var empresa in await catalogo.Empresas(User))
            foreach (var e in await catalogo.Establecimientos(User, empresa.Id))
                foreach (var p in await catalogo.Potreros(User, e.Id))
                    foreach (var c in await catalogo.Campanas(User, p.Id))
                        campos.Add(new
                        {
                            empresa = empresa.Nombre,
                            cuaderno = await catalogo.Cuaderno(User, c.Id)
                        });

        Response.Headers.CacheControl = "no-store";
        return Ok(new
        {
            usuarioId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value,
            usuario = User.Identity!.Name,
            fechaUtc = DateTime.UtcNow,
            campos
        });
    }

    [HttpGet("operaciones/{id:guid}")]
    public async Task<IActionResult> Operacion(Guid id) => Ok(await catalogo.OperacionRecibida(User, id));
}
