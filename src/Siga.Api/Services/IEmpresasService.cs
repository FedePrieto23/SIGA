using System.Security.Claims;
using Siga.Web.Models;

namespace Siga.Web.Services;

public interface IEmpresasService
{
    Task<List<EmpresaVista>> Empresas(ClaimsPrincipal actor);
}
