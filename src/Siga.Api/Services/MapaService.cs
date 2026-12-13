using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Models;

namespace Siga.Web.Services;

public record PuntoEstablecimientoMapa(int Id, string Nombre, string Empresa, double Latitud, double Longitud);
public record LimitesInput(Guid Version, string GeoJson, string Motivo);
public class PuntoPotreroInput : UbicacionInput
{
    public Guid Version
    {
        get; set;
    }
}

public partial class CatalogoService
{
    public async Task GuardarPuntoPotrero(ClaimsPrincipal actor, int potreroId, PuntoPotreroInput input)
    {
        Validar(input);

        if (!input.Latitud.HasValue || !input.Longitud.HasValue)
            throw new ReglaException("Elegí un punto en el mapa antes de guardar.");

        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var potrero = await AccesoPotrero(db, actor, potreroId, editar: true);
        var empresa = await ComprobarTerritorioActivo(db, potrero);
        VersionActual(potrero.Version, input.Version);

        var antes = JsonSerializer.Serialize(Vista(potrero));
        potrero.Latitud = input.Latitud;
        potrero.Longitud = input.Longitud;
        potrero.Version = Guid.NewGuid();
        await RegistrarCambio(db, actor, empresa, "Potrero", potreroId, "Ubicación actualizada",
            antes, Vista(potrero), "Punto seleccionado en el mapa.");
        await tx.CommitAsync();
    }

    public async Task GuardarLimites(ClaimsPrincipal actor, int potreroId, LimitesInput input)
    {
        var motivo = Motivo(input.Motivo);

        if (string.IsNullOrWhiteSpace(input.GeoJson) || input.GeoJson.Length > 30000)
            throw new ReglaException("Ingresá un polígono GeoJSON de hasta 200 vértices.");
        try
        {
            using var doc = JsonDocument.Parse(input.GeoJson);
            var root = doc.RootElement;

            if (root.GetProperty("type").GetString() != "Polygon")
                throw new FormatException();

            var rings = root.GetProperty("coordinates");

            if (rings.GetArrayLength() != 1)
                throw new FormatException();

            var puntos = rings[0].EnumerateArray().Select(p => p.EnumerateArray().Select(x => x.GetDouble()).ToArray()).ToArray();

            if (puntos.Length < 4 || puntos.Length > 201 || puntos.Any(p => p.Length != 2 || !double.IsFinite(p[0]) || !double.IsFinite(p[1]) || Math.Abs(p[0]) > 180 || Math.Abs(p[1]) > 90) || !puntos[0].SequenceEqual(puntos[^1]))
                throw new FormatException();

            var area = 0d;

            for (var i = 0; i < puntos.Length - 1; i++)
            {
                if (puntos[i].SequenceEqual(puntos[i + 1]))
                    throw new FormatException();

                area += puntos[i][0] * puntos[i + 1][1] - puntos[i + 1][0] * puntos[i][1];
            }
            if (Math.Abs(area) < 1e-12)
                throw new FormatException();

            double Cruz(double[] a, double[] b, double[] c) => (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);

            for (int i = 0; i < puntos.Length - 1; i++)
                for (int j = i + 2; j < puntos.Length - 1; j++)
                {
                    if (i == 0 && j == puntos.Length - 2)
                        continue;
                    if (Math.Max(puntos[i][0], puntos[i + 1][0]) < Math.Min(puntos[j][0], puntos[j + 1][0]) || Math.Max(puntos[j][0], puntos[j + 1][0]) < Math.Min(puntos[i][0], puntos[i + 1][0]) || Math.Max(puntos[i][1], puntos[i + 1][1]) < Math.Min(puntos[j][1], puntos[j + 1][1]) || Math.Max(puntos[j][1], puntos[j + 1][1]) < Math.Min(puntos[i][1], puntos[i + 1][1]))
                        continue;
                    if (Cruz(puntos[i], puntos[i + 1], puntos[j]) * Cruz(puntos[i], puntos[i + 1], puntos[j + 1]) <= 0 &&
                        Cruz(puntos[j], puntos[j + 1], puntos[i]) * Cruz(puntos[j], puntos[j + 1], puntos[i + 1]) <= 0)
                        throw new FormatException();
                }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException) { throw new ReglaException("El límite debe ser un polígono simple cerrado, sin cruces, de 3 a 200 vértices [longitud, latitud]."); }

        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var p = await AccesoPotrero(db, actor, potreroId);

        if (!Gestiona(await RolEnCampo(db, actor, p.EstablecimientoId)))
            throw new ReglaException("Los límites los actualiza administración o agronomía.", 403);

        var empresa = await ComprobarTerritorioActivo(db, p);
        VersionActual(p.Version, input.Version);
        var antes = JsonSerializer.Serialize(Vista(p));
        p.LimitesGeoJson = input.GeoJson;
        p.Version = Guid.NewGuid();
        await RegistrarCambio(db, actor, empresa, "Potrero", potreroId, "Límites actualizados", antes, Vista(p), motivo);
        await tx.CommitAsync();
    }

    public async Task<List<PuntoEstablecimientoMapa>> PuntosEstablecimientos(ClaimsPrincipal actor)
    {
        var puntos = new List<PuntoEstablecimientoMapa>();

        foreach (var empresa in (await Empresas(actor)).Where(e => e.Activa))
        {
            foreach (var establecimiento in await Establecimientos(actor, empresa.Id))
            {
                if (establecimiento.Activo && establecimiento.Latitud is double latitud && establecimiento.Longitud is double longitud)
                    puntos.Add(new(establecimiento.Id, establecimiento.Nombre, empresa.Nombre, latitud, longitud));
            }
        }

        return puntos;
    }

    public async Task<List<object>> Mapa(ClaimsPrincipal actor)
    {
        List<object> lista = [];

        foreach (var empresa in await Empresas(actor))
            foreach (var e in await Establecimientos(actor, empresa.Id))
                foreach (var p in await Potreros(actor, e.Id))
                {
                    var puede = await PuedeGestionarCampanas(actor, e.Id);
                    List<object> eventos = [];

                    foreach (var c in await Campanas(actor, p.Id))
                        foreach (var ev in (await Cuaderno(actor, c.Id)).Eventos.Where(x => x.Activo && x.Latitud.HasValue))
                            eventos.Add(new
                            {
                                ev.Id,
                                ev.Tipo,
                                ev.Descripcion,
                                ev.Latitud,
                                ev.Longitud,
                                campanaId = c.Id,
                                campana = c.Nombre
                            });

                    lista.Add(new
                    {
                        empresa = empresa.Nombre,
                        establecimiento = e.Nombre,
                        potrero = p,
                        puedeEditar = puede && p.Activo && e.Activo && empresa.Activa,
                        puedeEditarUbicacion = e.PuedeEditar && p.Activo && e.Activo && empresa.Activa,
                        eventos
                    });
                }

        return lista;
    }
}
