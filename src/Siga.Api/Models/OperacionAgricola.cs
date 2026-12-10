using System.ComponentModel.DataAnnotations;

namespace Siga.Web.Models;

public class Evento
{
    public int Id
    {
        get; set;
    }
    public int CampanaId
    {
        get; set;
    }
    public Campana Campana { get; set; } = null!;
    public string Tipo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public DateTimeOffset FechaOcurrencia
    {
        get; set;
    }
    public DateTime FechaRecepcionUtc { get; set; } = DateTime.UtcNow;
    public string AutorId { get; set; } = "";
    public string Autor { get; set; } = "";
    public double? Latitud
    {
        get; set;
    }
    public double? Longitud
    {
        get; set;
    }
    public bool Activo { get; set; } = true;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class Fotografia
{
    public int Id
    {
        get; set;
    }
    public int EventoId
    {
        get; set;
    }
    public Evento Evento { get; set; } = null!;
    public byte[] Contenido { get; set; } = [];
    public string TipoContenido { get; set; } = "";
    public string HuellaSha256 { get; set; } = "";
    public string AutorCaptura { get; set; } = "";
    public DateTimeOffset? FechaCaptura
    {
        get; set;
    }
    public double? Latitud
    {
        get; set;
    }
    public double? Longitud
    {
        get; set;
    }
    public string OrigenDatos { get; set; } = "";
    public string CargadaPor { get; set; } = "";
    public DateTime FechaRecepcionUtc { get; set; } = DateTime.UtcNow;
}

public class TareaAgricola
{
    public int Id
    {
        get; set;
    }
    public int CampanaId
    {
        get; set;
    }
    public Campana Campana { get; set; } = null!;
    public int? EventoId
    {
        get; set;
    }
    public Evento? Evento
    {
        get; set;
    }
    public string Tipo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public DateOnly FechaPrevista { get; set; } = FechaOperativa.Hoy;
    public string? AsignadoUsuarioId
    {
        get; set;
    }
    public string Responsable { get; set; } = "";
    public bool Externa
    {
        get; set;
    }
    public string Estado { get; set; } = "Pendiente";
    public string Creador { get; set; } = "";
    public DateTime FechaRegistroUtc { get; set; } = DateTime.UtcNow;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class Jornada
{
    public int Id
    {
        get; set;
    }
    public int TareaAgricolaId
    {
        get; set;
    }
    public TareaAgricola TareaAgricola { get; set; } = null!;
    public DateOnly Fecha
    {
        get; set;
    }
    public string Ejecutor { get; set; } = "";
    public string TrabajoRealizado { get; set; } = "";
    public string Autor { get; set; } = "";
    public DateTime FechaRecepcionUtc { get; set; } = DateTime.UtcNow;
    public decimal CostoTrabajo
    {
        get; set;
    }
    public string Moneda { get; set; } = "UYU";
    public bool Activa { get; set; } = true;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
    public List<RecursoUtilizado> Recursos { get; set; } = [];
}

public class RecursoUtilizado
{
    public int Id
    {
        get; set;
    }
    public int JornadaId
    {
        get; set;
    }
    public Jornada Jornada { get; set; } = null!;
    public string Clase { get; set; } = "Insumo";
    public string Nombre { get; set; } = "";
    public decimal Cantidad
    {
        get; set;
    }
    public string Unidad { get; set; } = "";
    public decimal CostoUnitario
    {
        get; set;
    }
    public bool Vigente { get; set; } = true;
}

public class Evaluacion
{
    public int Id
    {
        get; set;
    }
    public int TareaAgricolaId
    {
        get; set;
    }
    public TareaAgricola TareaAgricola { get; set; } = null!;
    public DateOnly Fecha
    {
        get; set;
    }
    public string Resultado { get; set; } = "";
    public string Observaciones { get; set; } = "";
    public string Evaluador { get; set; } = "";
    public bool Activa { get; set; } = true;
    public DateTime FechaRegistroUtc { get; set; } = DateTime.UtcNow;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

// La clave estable permite reconocer un reintento del celular sin duplicar el hecho.
public class OperacionCampo
{
    public string UsuarioId { get; set; } = "";
    public Guid OperacionId
    {
        get; set;
    }
    public string Huella { get; set; } = "";
    public string Tipo { get; set; } = "";
    public int RegistroId
    {
        get; set;
    }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

public class UbicacionInput : IValidatableObject
{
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

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Latitud.HasValue != Longitud.HasValue || (Latitud.HasValue && (!double.IsFinite(Latitud.Value) || !double.IsFinite(Longitud!.Value))))
            yield return new("Ingresá ambas coordenadas válidas, o dejá las dos vacías.");
    }
}
public class FotoInput : UbicacionInput
{
    [Required(ErrorMessage = "Completá este dato."), StringLength(150, ErrorMessage = "Revisá la longitud del texto.")] public string AutorCaptura { get; set; } = "No identificado";
    public DateTimeOffset? FechaCaptura
    {
        get; set;
    }
    [Required(ErrorMessage = "Completá este dato."), StringLength(150, ErrorMessage = "Revisá la longitud del texto.")] public string OrigenDatos { get; set; } = "Galería; datos declarados manualmente";
    [Required(ErrorMessage = "Completá este dato.")] public string Base64 { get; set; } = "";
}
public class EventoInput : UbicacionInput
{
    public Guid OperacionId { get; set; } = Guid.NewGuid();
    public Guid Version
    {
        get; set;
    }
    [Required(ErrorMessage = "Completá este dato."), StringLength(80, MinimumLength = 2, ErrorMessage = "Revisá la longitud del texto.")] public string Tipo { get; set; } = "";
    [Required(ErrorMessage = "Completá este dato."), StringLength(2000, MinimumLength = 5, ErrorMessage = "Revisá la longitud del texto.")] public string Descripcion { get; set; } = "";
    public DateTimeOffset FechaOcurrencia { get; set; } = DateTimeOffset.Now;
    [StringLength(300, ErrorMessage = "Revisá la longitud del texto.")] public string Motivo { get; set; } = "";
    public List<FotoInput> Fotos { get; set; } = [];
}
public class TareaInput
{
    public Guid OperacionId { get; set; } = Guid.NewGuid();
    public Guid Version
    {
        get; set;
    }
    public int? EventoId
    {
        get; set;
    }
    [Required(ErrorMessage = "Completá este dato."), StringLength(80, MinimumLength = 2, ErrorMessage = "Revisá la longitud del texto.")] public string Tipo { get; set; } = "";
    [Required(ErrorMessage = "Completá este dato."), StringLength(2000, MinimumLength = 5, ErrorMessage = "Revisá la longitud del texto.")] public string Descripcion { get; set; } = "";
    public DateOnly FechaPrevista { get; set; } = FechaOperativa.Hoy;
    public string? AsignadoUsuarioId
    {
        get; set;
    }
    [Required(ErrorMessage = "Completá este dato."), StringLength(150, ErrorMessage = "Revisá la longitud del texto.")] public string Responsable { get; set; } = "";
    public bool Externa
    {
        get; set;
    }
    [StringLength(300, ErrorMessage = "Revisá la longitud del texto.")] public string Motivo { get; set; } = "";
}
public class RecursoInput
{
    [Required(ErrorMessage = "Completá este dato.")] public string Clase { get; set; } = "Insumo";
    [Required(ErrorMessage = "Completá este dato."), StringLength(150, ErrorMessage = "Revisá la longitud del texto.")] public string Nombre { get; set; } = "";
    [Range(typeof(decimal), "0.0001", "1000000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ingresá una cantidad válida dentro del rango permitido.")] public decimal Cantidad { get; set; } = 1;
    [Required(ErrorMessage = "Completá este dato."), StringLength(30, ErrorMessage = "Revisá la longitud del texto.")] public string Unidad { get; set; } = "";
    [Range(typeof(decimal), "0", "1000000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ingresá una cantidad válida dentro del rango permitido.")]
    public decimal CostoUnitario
    {
        get; set;
    }
}
public class JornadaInput
{
    public Guid OperacionId { get; set; } = Guid.NewGuid();
    public Guid Version
    {
        get; set;
    }
    public Guid VersionTarea
    {
        get; set;
    }
    public DateOnly Fecha { get; set; } = FechaOperativa.Hoy;
    [Required(ErrorMessage = "Completá este dato."), StringLength(150, ErrorMessage = "Revisá la longitud del texto.")] public string Ejecutor { get; set; } = "";
    [Required(ErrorMessage = "Completá este dato."), StringLength(2000, MinimumLength = 5, ErrorMessage = "Revisá la longitud del texto.")] public string TrabajoRealizado { get; set; } = "";
    [Range(typeof(decimal), "0", "1000000000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ingresá una cantidad válida dentro del rango permitido.")]
    public decimal CostoTrabajo
    {
        get; set;
    }
    public string Moneda { get; set; } = "UYU";
    public List<RecursoInput> Recursos { get; set; } = [];
    [StringLength(300, ErrorMessage = "Revisá la longitud del texto.")] public string Motivo { get; set; } = "";
}
public class EvaluacionInput
{
    public Guid Version
    {
        get; set;
    }
    public DateOnly Fecha { get; set; } = FechaOperativa.Hoy;
    [Required(ErrorMessage = "Completá este dato.")] public string Resultado { get; set; } = "Favorable";
    [Required(ErrorMessage = "Completá este dato."), StringLength(2000, MinimumLength = 5, ErrorMessage = "Revisá la longitud del texto.")] public string Observaciones { get; set; } = "";
    [StringLength(300, ErrorMessage = "Revisá la longitud del texto.")] public string Motivo { get; set; } = "";
}
public record TareaEstadoInput(Guid Version, string Estado, string Motivo);
public record CapturaCampoVista(int Id, string Campana, string Potrero, string Establecimiento,
    bool PuedeObservar, List<TareaCampoVista> Tareas, TareaNoDisponibleVista? TareaNoDisponible = null, int? PotreroId = null);
public record TareaNoDisponibleVista(int Id, string Motivo);
public record RevisionJornadaVista(string Estado, string Mensaje, Guid? Version = null,
    string? Tipo = null, string? Descripcion = null, string? EstadoTarea = null);
public record AvisoTareaVista(int Id, string Tipo, string Campana, string Potrero, string Establecimiento);
public record TareaCampoVista(int Id, string Tipo, string Descripcion, Guid Version);
public record FotoVista(int Id, string AutorCaptura, DateTimeOffset? FechaCaptura, double? Latitud,
    double? Longitud, string OrigenDatos, string CargadaPor, DateTime FechaRecepcionUtc, string HuellaSha256);
public record EventoVista(int Id, string Tipo, string Descripcion, DateTimeOffset FechaOcurrencia,
    DateTime FechaRecepcionUtc, string Autor, double? Latitud, double? Longitud, bool Activo, Guid Version, List<FotoVista> Fotos);
public record RecursoVista(string Clase, string Nombre, decimal Cantidad, string Unidad, decimal? CostoUnitario);
public record JornadaVista(int Id, DateOnly Fecha, string Ejecutor, string TrabajoRealizado, string Autor,
    decimal? CostoTrabajo, string Moneda, bool Activa, Guid Version, List<RecursoVista> Recursos, decimal? Total);
public record EvaluacionVista(int Id, DateOnly Fecha, string Resultado, string Observaciones, string Evaluador,
    bool Activa, Guid Version, int DiasDesdeUltimaJornada);
public record TareaVista(int Id, int? EventoId, string Tipo, string Descripcion, DateOnly FechaPrevista,
    string? AsignadoUsuarioId, string Responsable, bool Externa, string Estado, Guid Version,
    List<JornadaVista> Jornadas, List<EvaluacionVista> Evaluaciones);
public record UsuarioAsignable(string Id, string Nombre, string Rol);
public record TotalMoneda(string Moneda, decimal Total);
public record CuadernoVista(CampanaVista Campana, PotreroVista Potrero, EstablecimientoVista Establecimiento,
    string Rol, bool PuedeGestionar, bool PuedeRegistrar, bool PuedeVerCostos, List<EventoVista> Eventos,
    List<TareaVista> Tareas, List<UsuarioAsignable> Usuarios, List<TotalMoneda> Costos);
