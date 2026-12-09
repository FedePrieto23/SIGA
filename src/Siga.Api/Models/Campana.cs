using System.ComponentModel.DataAnnotations;

namespace Siga.Web.Models;

public class Campana
{
    public int Id
    {
        get; set;
    }
    public int PotreroId
    {
        get; set;
    }
    public Potrero Potrero { get; set; } = null!;
    [MaxLength(100)] public string Nombre { get; set; } = "";
    public string NombreNormalizado { get; set; } = "";
    [MaxLength(100)] public string Cultivo { get; set; } = "";
    public DateOnly FechaInicio
    {
        get; set;
    }
    public DateOnly? FechaCierre
    {
        get; set;
    }
    [MaxLength(30)]
    public string? ResultadoCierre
    {
        get; set;
    }
    public decimal? ProduccionKg
    {
        get; set;
    }
    [MaxLength(300)]
    public string? MotivoCierre
    {
        get; set;
    }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class CampanaInput : EmpresaInput, IValidatableObject
{
    [Required(ErrorMessage = "Indicá el cultivo.")]
    [StringLength(100)] public string Cultivo { get; set; } = "";
    public DateOnly FechaInicio { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FechaInicio == default || FechaInicio > DateOnly.FromDateTime(DateTime.Today))
            yield return new("La apertura debe tener una fecha válida, hasta hoy.", [nameof(FechaInicio)]);
    }
}

public class CierreCampanaInput : IValidatableObject
{
    public Guid Version
    {
        get; set;
    }
    public DateOnly FechaCierre { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [Required] public string Resultado { get; set; } = "Cosecha";
    [Range(typeof(decimal), "0", "1000000000000", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "La producción debe estar entre 0 y un billón de kg.")]
    public decimal? ProduccionKg
    {
        get; set;
    }
    [Required, StringLength(300, MinimumLength = 5, ErrorMessage = "Explicá el cierre en entre 5 y 300 caracteres.")]
    public string Motivo { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FechaCierre == default || FechaCierre > DateOnly.FromDateTime(DateTime.Today))
            yield return new("El cierre debe tener una fecha válida, hasta hoy.", [nameof(FechaCierre)]);
        if (Resultado is not ("Cosecha" or "Pérdida" or "Otro"))
            yield return new("Elegí un resultado de cierre válido.", [nameof(Resultado)]);
        if (Resultado == "Cosecha" && ProduccionKg is null)
            yield return new("Ingresá la producción cosechada en kg.", [nameof(ProduccionKg)]);
        if (Resultado == "Pérdida" && ProduccionKg is not null and not 0)
            yield return new("Una pérdida sin cosecha debe tener producción cero o vacía.", [nameof(ProduccionKg)]);
    }
}

public record CampanaVista(int Id, int PotreroId, string Nombre, string Cultivo, DateOnly FechaInicio,
    DateOnly? FechaCierre, string? ResultadoCierre, decimal? ProduccionKg, string? MotivoCierre, Guid Version);
