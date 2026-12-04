using Siga.Web.Models;

namespace Siga.Api.Repositories;

public interface IEmpresasRepository
{
    Task<List<EmpresaVista>> ListarPorUsuario(string usuarioId);
}
