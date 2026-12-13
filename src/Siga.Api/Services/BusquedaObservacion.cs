using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Siga.Web.Services;

public static class BusquedaObservacion
{
    private static readonly HashSet<string> PalabrasConsulta = new(
        "a al alguna algunas algun algunos ahora ayer de del donde el ella en esta estas este estos eso fue fueron ha han hay hace hoy la las le les lo los me mi mis no nos o por para poco que recibi recibida recibidas recibiste recibio recibieron recibido recibidos recien reciente recientes registro registros se si su te tu tus ultimo ultima ultimos ultimas una un unas unos y ya vos observacion observaciones observaste llego llegaron llegado envio enviaron envie enviada enviadas enviado enviados minutos minuto buscar busca buscame encontrar encontre muestra mostrame mostrar sabes saber puede podes confirmar confirmame cual cuales quiero".Split(' '));

    public static string Normalizar(string texto) =>
        string.Concat(texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

    private static string[] Palabras(string texto) =>
        Regex.Matches(Normalizar(texto), "[a-z0-9]+").Select(m => m.Value).ToArray();

    public static string[] Terminos(string texto) =>
        Palabras(Regex.Replace(Normalizar(texto), @"\b\d+\s+minutos?\b", "")).Where(p => !PalabrasConsulta.Contains(p) && p != "potrero" && p != "campana").Distinct().ToArray();

    public static bool ConsultaTareas(string normalizado) =>
        Regex.IsMatch(normalizado, @"\b(tareas?)\b") && !Regex.IsMatch(normalizado, @"\b(observaciones|observacion)\b");

    public static int? MinutosRecientes(string normalizado)
    {
        var explicito = Regex.Match(normalizado, @"\b(?:hace|ultimos?)\s+(\d+)\s+minutos?\b");

        if (explicito.Success)
        {
            if (!int.TryParse(explicito.Groups[1].Value, out var minutos) || minutos < 1 || minutos > 1440)
                throw new ReglaException("Indicá una ventana de entre 1 y 1440 minutos.");

            return minutos;
        }

        return Reciente(normalizado) ? 15 : null;
    }

    public static bool Reciente(string normalizado) =>
        Regex.IsMatch(normalizado, @"\b(recien|recientes?|ultimas?|ultimos?)\b") ||
        normalizado.Contains("estos minutos") || normalizado.Contains("hace poco") || normalizado.Contains("hace unos minutos") || Regex.IsMatch(normalizado, @"\bhace\s+\d+\s+minutos?\b");

    public static bool Coincide(string descripcion, string[] terminos)
    {
        var palabras = Palabras(descripcion);

        return terminos.All(t => palabras.Any(p => CoincidePalabra(t, p)));
    }

    private static bool CoincidePalabra(string a, string b)
    {
        if (a == b)
            return true;
        if (Math.Min(a.Length, b.Length) < 4 || Math.Abs(a.Length - b.Length) > 1)
            return false;
        if (a.Length > b.Length)
            (a, b) = (b, a);

        int i = 0, j = 0, diferencias = 0;

        while (i < a.Length && j < b.Length)
        {
            if (a[i] == b[j])
            {
                i++;
                j++;
                continue;
            }
            if (++diferencias > 1)
                return false;
            if (a.Length != b.Length)
                j++;
            else if (i + 1 < a.Length && a[i] == b[j + 1] && a[i + 1] == b[j])
            {
                i += 2;
                j += 2;
            }
            else
            {
                i++;
                j++;
            }
        }

        return diferencias + (b.Length - j) <= 1;
    }
}
