using Siga.Web.Data;

namespace Siga.Web.Models;

public enum RolEmpresa
{
    Administrador, Agronomo, Operario, Contratista
}

public class PertenenciaEmpresa
{
    public string UsuarioId { get; set; } = "";
    public ApplicationUser Usuario { get; set; } = null!;
    public int EmpresaId
    {
        get; set;
    }
    public Empresa Empresa { get; set; } = null!;
    public RolEmpresa Rol
    {
        get; set;
    }
    public bool Activa { get; set; } = true;
    [System.ComponentModel.DataAnnotations.ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class AsignacionEstablecimiento
{
    public string UsuarioId { get; set; } = "";
    public ApplicationUser Usuario { get; set; } = null!;
    public int EstablecimientoId
    {
        get; set;
    }
    public Establecimiento Establecimiento { get; set; } = null!;
}
