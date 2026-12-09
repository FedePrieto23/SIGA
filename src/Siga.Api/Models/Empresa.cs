using System.ComponentModel.DataAnnotations;

namespace Siga.Web.Models;

public class Empresa
{
    public int Id
    {
        get; set;
    }
    [MaxLength(100)] public string Nombre { get; set; } = "";
    public bool Activa { get; set; } = true;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}
