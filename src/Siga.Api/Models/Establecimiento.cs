using System.ComponentModel.DataAnnotations;

namespace Siga.Web.Models;

public class Establecimiento
{
    public int Id
    {
        get; set;
    }
    public int EmpresaId
    {
        get; set;
    }
    public Empresa Empresa { get; set; } = null!;
    [MaxLength(100)] public string Nombre { get; set; } = "";
    public string NombreNormalizado { get; set; } = "";
    [MaxLength(200)] public string Ubicacion { get; set; } = "";
    [MaxLength(150)] public string Responsable { get; set; } = "";
    public double? Latitud
    {
        get; set;
    }
    public double? Longitud
    {
        get; set;
    }
    public decimal SuperficieHectareas
    {
        get; set;
    }
    public bool Activo { get; set; } = true;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}
