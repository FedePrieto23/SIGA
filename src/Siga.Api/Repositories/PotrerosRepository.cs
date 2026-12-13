using Microsoft.EntityFrameworkCore;
using Siga.Web.Data;
using Siga.Web.Models;

namespace Siga.Api.Repositories;

public class PotrerosRepository : IPotrerosRepository
{
    public Task<List<PotreroVista>> Listar(ApplicationDbContext db, int establecimientoId) =>
        db.Potreros.AsNoTracking()
            .Where(p => p.EstablecimientoId == establecimientoId)
            .OrderBy(p => p.Nombre)
            .Select(p => new PotreroVista(p.Id, p.EstablecimientoId, p.Nombre, p.SuperficieHectareas,
                p.ReferenciaLimites, p.Latitud, p.Longitud, p.Activo, p.Version, p.LimitesGeoJson))
            .ToListAsync();

    public Task<Potrero?> Buscar(ApplicationDbContext db, int id, int? establecimientoId = null) =>
        db.Potreros.SingleOrDefaultAsync(p => p.Id == id &&
            (!establecimientoId.HasValue || p.EstablecimientoId == establecimientoId.Value));

    public Task<bool> ExisteNombre(ApplicationDbContext db, int establecimientoId, string nombre, int? exceptoId) =>
        db.Potreros.AnyAsync(p => p.EstablecimientoId == establecimientoId && p.NombreNormalizado == nombre
            && (!exceptoId.HasValue || p.Id != exceptoId.Value));

    public Task<bool> HayActivos(ApplicationDbContext db, int establecimientoId) =>
        db.Potreros.AnyAsync(p => p.EstablecimientoId == establecimientoId && p.Activo);

    public void Agregar(ApplicationDbContext db, Potrero potrero) => db.Potreros.Add(potrero);
}
