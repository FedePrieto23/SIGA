using System.ComponentModel.DataAnnotations;

namespace Siga.Web.Models;

public class Potrero
{
    public int Id
    {
        get; set;
    }
    public int EstablecimientoId
    {
        get; set;
    }
    public Establecimiento Establecimiento { get; set; } = null!;
    [MaxLength(100)] public string Nombre { get; set; } = "";
    public string NombreNormalizado { get; set; } = "";
    public decimal SuperficieHectareas
    {
        get; set;
    }
    [MaxLength(500)] public string ReferenciaLimites { get; set; } = "";
    public double? Latitud
    {
        get; set;
    }
    public double? Longitud
    {
        get; set;
    }
    public string? LimitesGeoJson
    {
        get; set;
    }
    public bool Activo { get; set; } = true;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}
