using System.Globalization;
using System.Text.RegularExpressions;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record FiltroObservacionesChat(string Dia, int? Desde, int? Hasta, bool RangoSolicitado,
    bool PorRecepcion, int? MinutosRecientes, string? Potrero, string[] Terminos)
{
    private const string Hora = @"(?:[01]?\d|2[0-4])(?::[0-5]\d)?";
    private static readonly Regex Intervalo = new(
        $@"\b(?:entre|desde|de)\s+(?:las\s+)?({Hora})\s*(?:horas?\s*)?(?:y|hasta|a)\s+(?:las\s+)?({Hora})(?![:\d])\b");
    private static readonly string[] HorasEnPalabras =
        ["cero", "una", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once", "doce",
         "trece", "catorce", "quince", "dieciseis", "diecisiete", "dieciocho", "diecinueve", "veinte", "veintiuno", "veintidos", "veintitres"];
    private static readonly Regex IntervaloPalabras = new(
        $@"\b(?:entre|desde|de)\s+(?:las\s+)?({Hora}|{string.Join("|", HorasEnPalabras)})(?: de la (manana|tarde|noche))?\s+(?:y|hasta|a)\s+(?:las\s+)?({Hora}|{string.Join("|", HorasEnPalabras)})(?: de la (manana|tarde|noche))?\b");
    private static readonly Regex NombrePotrero = new(@"\bpotrero\s+(\d{1,3})\b");
    private static readonly Regex Recepcion = new(@"\b(?:lleg\w*|recib\w*|recepcion\w*|entraron|envi\w*)\b");
    private static readonly Regex Ocurrencia = new(@"\b(?:ocurr\w*|paso|pasaron|suced\w*|observaron|hubo)\b");
    private static readonly Regex PreguntaHora = new(@"\b(?:cuando|a que hora|en que momento)\b");
    private static readonly Regex PalabrasHorario = new(
        @"\b(?:entre|desde|hasta|horas?|hoy|ayer|ocurr\w*|suced\w*|paso|pasaron|hubo|entraron|recepcion\w*|registro|registraron|franja|horario|horarias?)\b");

    public static bool PideHora(string normalizado) => PreguntaHora.IsMatch(normalizado);

    public bool EsTemporal => Dia != "" || RangoSolicitado || MinutosRecientes.HasValue;
    public bool Valido => !RangoSolicitado || (Dia != "" && Desde is >= 0 and < 1440 && Hasta is > 0 and <= 1440 && Desde < Hasta);

    public static FiltroObservacionesChat Interpretar(string pregunta)
    {
        var texto = BusquedaObservacion.Normalizar(pregunta);
        var dia = Regex.IsMatch(texto, @"\bayer\b") ? "ayer" : Regex.IsMatch(texto, @"\bhoy\b") ? "hoy" : "";
        var palabras = IntervaloPalabras.Match(texto);
        var rango = Intervalo.Match(texto);
        var desde = rango.Success ? Minuto(rango.Groups[1].Value) : null;
        var hasta = rango.Success ? Minuto(rango.Groups[2].Value) : null;

        if (palabras.Success && (!rango.Success || palabras.Groups[2].Success || palabras.Groups[4].Success))
        {
            var periodoDesde = palabras.Groups[2].Value;
            var periodoHasta = palabras.Groups[4].Value;
            desde = MinutoConPeriodo(palabras.Groups[1].Value, periodoDesde == "" ? periodoHasta : periodoDesde);
            hasta = MinutoConPeriodo(palabras.Groups[3].Value, periodoHasta == "" ? periodoDesde : periodoHasta);
        }
        var potrero = NombrePotrero.Match(texto);
        var solicitado = rango.Success || palabras.Success || Regex.IsMatch(texto, @"\b(?:entre|desde)\s+las\b") ||
            (dia != "" && Regex.IsMatch(texto, @"\b(?:entre|desde|hasta)\b"));
        var minutos = dia == "" && !solicitado ? BusquedaObservacion.MinutosRecientes(texto) : null;
        var recepcion = Recepcion.IsMatch(texto) || (minutos.HasValue && !Ocurrencia.IsMatch(texto));
        var resto = NombrePotrero.Replace(texto, "");

        if (palabras.Success && (!rango.Success || palabras.Groups[2].Success || palabras.Groups[4].Success))
            resto = IntervaloPalabras.Replace(resto, "");
        else if (rango.Success)
            resto = Intervalo.Replace(resto, "");
        if (dia != "" || solicitado || PideHora(texto))
            resto = PalabrasHorario.Replace(PreguntaHora.Replace(resto, ""), "");

        return new(dia, desde, hasta, solicitado, recepcion, minutos,
            potrero.Success ? "potrero " + potrero.Groups[1].Value : null, BusquedaObservacion.Terminos(resto));
    }

    private static int? MinutoConPeriodo(string valor, string periodo)
    {
        var indice = Array.IndexOf(HorasEnPalabras, valor);
        var minuto = indice >= 0 ? indice * 60 : Minuto(valor);

        if (minuto is null || periodo == "")
            return minuto;
        if (minuto >= 13 * 60)
            return minuto;
        if (periodo is "tarde" or "noche" && minuto < 12 * 60)
            return minuto + 12 * 60;

        return periodo == "manana" && minuto == 12 * 60 ? 0 : minuto;
    }

    public static int? Minuto(string valor)
    {
        var partes = valor.Split(':');

        if (partes.Length is < 1 or > 2 || !int.TryParse(partes[0], NumberStyles.None, CultureInfo.InvariantCulture, out var hora))
            return null;

        var minuto = 0;

        if (partes.Length == 2 && !int.TryParse(partes[1], NumberStyles.None, CultureInfo.InvariantCulture, out minuto))
            return null;
        if (hora < 0 || hora > 24 || minuto < 0 || minuto > 59 || (hora == 24 && minuto != 0))
            return null;

        return hora * 60 + minuto;
    }

    public DateTimeOffset Instante(EventoVista evento) => PorRecepcion
        ? FechaOperativa.RecepcionEnUruguay(evento.FechaRecepcionUtc) : FechaOperativa.EnUruguay(evento.FechaOcurrencia);

    public bool Incluye(EventoVista evento, DateTimeOffset ahora)
    {
        var instante = Instante(evento);

        if (MinutosRecientes is int minutos && (instante < ahora.AddMinutes(-minutos) || instante > ahora))
            return false;
        if (Dia != "" && FechaOperativa.Dia(instante) != FechaOperativa.Dia(ahora).AddDays(Dia == "ayer" ? -1 : 0))
            return false;
        if (RangoSolicitado && (instante.TimeOfDay.TotalMinutes < Desde || instante.TimeOfDay.TotalMinutes >= Hasta))
            return false;

        return Terminos.Length == 0 || BusquedaObservacion.Coincide(evento.Descripcion, Terminos);
    }

    public string Ventana(DateTimeOffset ahora)
    {
        var reloj = PorRecepcion ? "recepción del servidor" : "ocurrencia";
        if (MinutosRecientes is int minutos)
            return $"En los últimos {minutos} minutos (por {reloj})";
        if (Dia == "")
            return "En tus registros autorizados";

        var fecha = FechaOperativa.Dia(ahora).AddDays(Dia == "ayer" ? -1 : 0);
        var intervalo = RangoSolicitado ? $" entre {HoraTexto(Desde!.Value)} y {HoraTexto(Hasta!.Value)} (fin no incluido)" : "";

        return $"El {fecha:dd/MM/yyyy}{intervalo}, por {reloj} (Uruguay)";
    }

    private static string HoraTexto(int minutos) => $"{minutos / 60:00}:{minutos % 60:00}";
}
