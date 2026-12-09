using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Siga.Web.Models;

namespace Siga.Web.Services;

public class DirectorioClient(IHttpClientFactory clientes, IOptionsMonitor<CookieAuthenticationOptions> opciones)
{
    public async Task<FichaEstablecimientoVista> Establecimiento(HttpContext contexto, int id)
    {
        using var http = CrearCliente(contexto);
        return await http.GetFromJsonAsync<FichaEstablecimientoVista>(
            $"api/establecimientos/{id}/ficha", contexto.RequestAborted)
            ?? throw new System.Text.Json.JsonException("La API devolvió una ficha vacía.");
    }

    private HttpClient CrearCliente(HttpContext contexto)
    {
        // El cliente pertenece a esta petición. Solo la API configurada recibe la sesión.
        var cookie = opciones.Get(IdentityConstants.ApplicationScheme);
        var nombre = cookie.Cookie.Name!;
        var sesion = cookie.CookieManager.GetRequestCookie(contexto, nombre);

        if (string.IsNullOrEmpty(sesion))
            throw new HttpRequestException("La consulta requiere una sesión.");

        var http = clientes.CreateClient("Siga.Api");
        http.DefaultRequestHeaders.Add("Cookie", $"{nombre}={sesion}");
        return http;
    }

    public async Task<(PerfilUsuario Perfil, List<EmpresaVista> Empresas)> Cargar(HttpContext contexto)
    {
        using var http = CrearCliente(contexto);
        var perfil = await http.GetFromJsonAsync<PerfilUsuario>("api/perfil", contexto.RequestAborted);
        var empresas = await http.GetFromJsonAsync<List<EmpresaVista>>("api/empresas", contexto.RequestAborted);

        if (perfil is null || empresas is null)
            throw new System.Text.Json.JsonException("La API devolvió un directorio incompleto.");
        return (perfil, empresas);
    }

    public async Task<(EmpresaVista Empresa, List<EstablecimientoVista> Establecimientos)> Ficha(HttpContext contexto, int id)
    {
        using var http = CrearCliente(contexto);
        var ruta = $"api/empresas/{id}";
        var empresa = await http.GetFromJsonAsync<EmpresaVista>(ruta, contexto.RequestAborted);
        var establecimientos = await http.GetFromJsonAsync<List<EstablecimientoVista>>(
            ruta + "/establecimientos", contexto.RequestAborted);

        if (empresa is null || establecimientos is null)
            throw new System.Text.Json.JsonException("La API devolvió una ficha incompleta.");
        return (empresa, establecimientos);
    }
}
