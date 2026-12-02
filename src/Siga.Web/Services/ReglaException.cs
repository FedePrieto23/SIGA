namespace Siga.Web.Services;

public sealed class ReglaException(string mensaje, int estado = 400) : Exception(mensaje)
{
    public int Estado { get; } = estado;
}
