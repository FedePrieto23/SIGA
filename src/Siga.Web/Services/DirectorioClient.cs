using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Siga.Web.Models;

namespace Siga.Web.Services;

public class DirectorioClient(IHttpClientFactory clientes, IOptionsMonitor<CookieAuthenticationOptions> opciones)
{
    public async Task<(PerfilUsuario Perfil, List<EmpresaVista> Empresas)> Cargar(HttpContext contexto)
    {
        // El cliente pertenece a esta petición. Solo la API configurada recibe la sesión.
        var cookie = opciones.Get(IdentityConstants.ApplicationScheme);
        var nombre = cookie.Cookie.Name!;
        var sesion = cookie.CookieManager.GetRequestCookie(contexto, nombre);
        if (string.IsNullOrEmpty(sesion))
            throw new HttpRequestException("La consulta requiere una sesión.");

        using var http = clientes.CreateClient("Siga.Api");
        http.DefaultRequestHeaders.Add("Cookie", $"{nombre}={sesion}");
        var perfil = await http.GetFromJsonAsync<PerfilUsuario>("api/perfil", contexto.RequestAborted);
        var empresas = await http.GetFromJsonAsync<List<EmpresaVista>>("api/empresas", contexto.RequestAborted);
        if (perfil is null || empresas is null)
            throw new System.Text.Json.JsonException("La API devolvió un directorio incompleto.");
        return (perfil, empresas);
    }
}
