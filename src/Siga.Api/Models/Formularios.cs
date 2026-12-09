using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Siga.Web.Models;

public class EmpresaInput
{
    [Required(ErrorMessage = "Ingresá el nombre.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre 2 y 100 caracteres.")]
    public string Nombre { get; set; } = "";
    public Guid Version
    {
        get; set;
    }
    [StringLength(300)] public string Motivo { get; set; } = "";
}

public class EstablecimientoInput : EmpresaInput, IValidatableObject
{
    private double? latitud;
    private double? longitud;
    private bool seEnvioLatitud;
    private bool seEnvioLongitud;

    [JsonIgnore]
    public bool CoordenadasIncluidas => seEnvioLatitud && seEnvioLongitud;

    [Range(-90, 90, ErrorMessage = "La latitud debe estar entre -90 y 90.")]
    public double? Latitud
    {
        get => latitud;
        set
        {
            latitud = value;
            seEnvioLatitud = true;
        }
    }

    [Range(-180, 180, ErrorMessage = "La longitud debe estar entre -180 y 180.")]
    public double? Longitud
    {
        get => longitud;
        set
        {
            longitud = value;
            seEnvioLongitud = true;
        }
    }

    [Required(ErrorMessage = "Ingresá la ubicación.")]
    [StringLength(200)] public string Ubicacion { get; set; } = "";
    [Required(ErrorMessage = "Indicá un responsable de contacto.")]
    [StringLength(150)] public string Responsable { get; set; } = "";
    [Range(typeof(decimal), "0.01", "1000000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "La superficie debe ser mayor que cero (mínimo 0,01 ha).")]
    public decimal SuperficieHectareas
    {
        get; set;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Latitud.HasValue != Longitud.HasValue)
            yield return new ValidationResult("Ingresá latitud y longitud juntas, o dejá ambas vacías.", [nameof(Latitud), nameof(Longitud)]);
    }
}

public class PotreroInput : EmpresaInput, IValidatableObject
{
    [Range(typeof(decimal), "0.01", "1000000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "La superficie debe ser mayor que cero (mínimo 0,01 ha).")]
    public decimal SuperficieHectareas
    {
        get; set;
    }
    [Required(ErrorMessage = "Describí una referencia de los límites del potrero.")]
    [StringLength(500)] public string ReferenciaLimites { get; set; } = "";
    [Range(-90, 90, ErrorMessage = "La latitud debe estar entre -90 y 90.")]
    public double? Latitud
    {
        get; set;
    }
    [Range(-180, 180, ErrorMessage = "La longitud debe estar entre -180 y 180.")]
    public double? Longitud
    {
        get; set;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Latitud.HasValue != Longitud.HasValue)
            yield return new ValidationResult("Ingresá latitud y longitud juntas, o dejá ambas vacías.", [nameof(Latitud), nameof(Longitud)]);
    }
}

public record EstadoInput(Guid Version, string Motivo);
public record FichaEstablecimientoVista(EstablecimientoVista Establecimiento, EmpresaVista Empresa, List<PotreroVista> Potreros);

public record PerfilUsuario(string Email, bool AdministradorPlataforma);
public record EmpresaVista(int Id, string Nombre, bool Activa, Guid Version, bool PuedeEditar);
public record EstablecimientoVista(int Id, int EmpresaId, string Nombre, string Ubicacion,
    string Responsable, decimal SuperficieHectareas, bool Activo, Guid Version, bool PuedeEditar,
    double? Latitud = null, double? Longitud = null);
public record PotreroVista(int Id, int EstablecimientoId, string Nombre, decimal SuperficieHectareas,
    string ReferenciaLimites, double? Latitud, double? Longitud, bool Activo, Guid Version, string? LimitesGeoJson = null);
