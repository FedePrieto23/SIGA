using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Api.Repositories;

public interface IPotrerosRepository
{
    Task<List<PotreroVista>> Listar(ApplicationDbContext db, int establecimientoId);

    Task<Potrero?> Buscar(ApplicationDbContext db, int id, int? establecimientoId = null);

    Task<bool> ExisteNombre(ApplicationDbContext db, int establecimientoId, string nombre, int? exceptoId);

    Task<bool> HayActivos(ApplicationDbContext db, int establecimientoId);

    void Agregar(ApplicationDbContext db, Potrero potrero);
}
