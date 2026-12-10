namespace Siga.Web.Models;

public static class FechaOperativa
{
    private static readonly TimeZoneInfo Zona = TimeZoneInfo.FindSystemTimeZoneById("America/Montevideo");

    public static DateOnly Dia(DateTimeOffset instante) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, Zona).DateTime);

    public static DateOnly Hoy => Dia(DateTimeOffset.UtcNow);

    public static bool EnCampana(DateOnly fecha, DateOnly apertura, DateTimeOffset ahora) =>
        fecha != default && fecha >= apertura && fecha <= Dia(ahora);

    public static bool OcurrenciaValida(DateTimeOffset instante, DateTimeOffset ahora) =>
        instante != default && instante <= ahora.AddMinutes(5);
}
