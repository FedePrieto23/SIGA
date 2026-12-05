using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Siga.Web.Models;
using Siga.Web.Services;

namespace Siga.Web.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken, Route("api")]
public class CatalogoController(CatalogoService catalogo) : ControllerBase
{
    [HttpGet("perfil")] public async Task<IActionResult> Perfil() => Ok(await catalogo.Perfil(User));
    [Authorize(Policy = "ConsultarCatalogo")]
    [HttpGet("empresas")]
    public async Task<IActionResult> Empresas([FromServices] IEmpresasService empresas) =>
        Ok(await empresas.Empresas(User));
    [HttpGet("empresas/{id:int}")] public async Task<IActionResult> Empresa(int id) => Ok(await catalogo.Empresa(User, id));
    [HttpPost("empresas")] public async Task<IActionResult> CrearEmpresa(EmpresaInput input)
    { var id = await catalogo.CrearEmpresa(User, input); return Created($"/api/empresas/{id}", new { id }); }
    [HttpPut("empresas/{id:int}")] public async Task<IActionResult> GuardarEmpresa(int id, EmpresaInput input)
    { await catalogo.GuardarEmpresa(User, id, input); return NoContent(); }
    [Authorize(Policy = "ConsultarCatalogo")]
    [HttpGet("empresas/{empresaId:int}/establecimientos")]
    public async Task<IActionResult> Establecimientos(int empresaId) => Ok(await catalogo.Establecimientos(User, empresaId));
    [Authorize(Policy = "ConsultarCatalogo")]
    [HttpGet("establecimientos/{id:int}/ficha")]
    public async Task<IActionResult> FichaEstablecimiento(int id) => Ok(await catalogo.FichaEstablecimiento(User, id));

    [HttpGet("establecimientos/{id:int}")]
    public async Task<IActionResult> Establecimiento(int id) => Ok(await catalogo.Establecimiento(User, id));
    [HttpPost("empresas/{empresaId:int}/establecimientos")]
    public async Task<IActionResult> CrearEstablecimiento(int empresaId, EstablecimientoInput input)
    { var id = await catalogo.GuardarEstablecimiento(User, empresaId, null, input); return Created($"/api/establecimientos/{id}", new { id }); }
    [HttpPut("empresas/{empresaId:int}/establecimientos/{id:int}")]
    public async Task<IActionResult> GuardarEstablecimiento(int empresaId, int id, EstablecimientoInput input)
    { await catalogo.GuardarEstablecimiento(User, empresaId, id, input); return NoContent(); }
    [HttpGet("establecimientos/{establecimientoId:int}/potreros")]
    public async Task<IActionResult> Potreros(int establecimientoId) => Ok(await catalogo.Potreros(User, establecimientoId));
    [HttpPost("establecimientos/{establecimientoId:int}/potreros")]
    public async Task<IActionResult> CrearPotrero(int establecimientoId, PotreroInput input)
    { var id = await catalogo.GuardarPotrero(User, establecimientoId, null, input); return Created($"/api/establecimientos/{establecimientoId}/potreros", new { id }); }
    [HttpPut("establecimientos/{establecimientoId:int}/potreros/{id:int}")]
    public async Task<IActionResult> GuardarPotrero(int establecimientoId, int id, PotreroInput input)
    { await catalogo.GuardarPotrero(User, establecimientoId, id, input); return NoContent(); }
    [HttpPost("estado/{entidad}/{id:int}")]
    public async Task<IActionResult> Estado(string entidad, int id, EstadoInput input)
    { await catalogo.CambiarEstado(User, entidad, id, input); return NoContent(); }
    [HttpGet("potreros/{id:int}")]
    public async Task<IActionResult> Potrero(int id) => Ok(await catalogo.Potrero(User, id));
    [HttpGet("potreros/{potreroId:int}/campanas")]
    public async Task<IActionResult> Campanas(int potreroId) => Ok(await catalogo.Campanas(User, potreroId));
    [HttpPost("potreros/{potreroId:int}/campanas")]
    public async Task<IActionResult> CrearCampana(int potreroId, CampanaInput input)
    { var id = await catalogo.GuardarCampana(User, potreroId, null, input); return Created($"/api/potreros/{potreroId}/campanas", new { id }); }
    [HttpPut("potreros/{potreroId:int}/campanas/{id:int}")]
    public async Task<IActionResult> GuardarCampana(int potreroId, int id, CampanaInput input)
    { await catalogo.GuardarCampana(User, potreroId, id, input); return NoContent(); }
    [HttpPost("potreros/{potreroId:int}/campanas/{id:int}/cierre")]
    public async Task<IActionResult> CerrarCampana(int potreroId, int id, CierreCampanaInput input)
    { await catalogo.CerrarCampana(User, potreroId, id, input); return NoContent(); }
    [HttpGet("empresas/{empresaId:int}/historia")]
    public async Task<IActionResult> Historia(int empresaId) => Ok(await catalogo.Historia(User, empresaId));
}
