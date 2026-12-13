using Microsoft.EntityFrameworkCore;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Api.Repositories;

public class EmpresasRepository(IDbContextFactory<ApplicationDbContext> factory) : IEmpresasRepository
{
    public async Task<List<EmpresaVista>> ListarPorUsuario(string usuarioId)
    {
        await using var db = await factory.CreateDbContextAsync();

        return await db.PertenenciasEmpresa.AsNoTracking()
            .Where(p => p.UsuarioId == usuarioId && p.Activa)
            .OrderBy(p => p.Empresa.Nombre)
            .Select(p => new EmpresaVista(p.EmpresaId, p.Empresa.Nombre, p.Empresa.Activa,
                p.Empresa.Version, p.Rol == RolEmpresa.Administrador))
            .ToListAsync();
    }
}
