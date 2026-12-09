using System.Security.Claims;
using Siga.Web.Models;

namespace Siga.Web.Services;

public interface IPotrerosService
{
    Task<FichaEstablecimientoVista> FichaEstablecimiento(ClaimsPrincipal actor, int id);

    Task<List<PotreroVista>> Potreros(ClaimsPrincipal actor, int establecimientoId);

    Task<PotreroVista> Potrero(ClaimsPrincipal actor, int id);

    Task<int> GuardarPotrero(ClaimsPrincipal actor, int establecimientoId, int? id, PotreroInput input);
}
