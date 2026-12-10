namespace Siga.Web.Models;

public static class FechaOperativa
{
    private static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("America/Montevideo");

    public static DateTimeOffset EnUruguay(DateTimeOffset instante) => TimeZoneInfo.ConvertTime(instante, Zona);

    public static DateTimeOffset RecepcionEnUruguay(DateTime utc) =>
        EnUruguay(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)));

    public static DateOnly Dia(DateTimeOffset instante) => DateOnly.FromDateTime(EnUruguay(instante).DateTime);

    public static DateOnly Hoy => Dia(DateTimeOffset.UtcNow);

    public static bool EnCampana(DateOnly fecha, DateOnly apertura, DateTimeOffset ahora) =>
        fecha != default && fecha >= apertura && fecha <= Dia(ahora);

    public static bool OcurrenciaValida(DateTimeOffset instante, DateTimeOffset ahora) =>
        instante != default && instante <= ahora.AddMinutes(5);
}
