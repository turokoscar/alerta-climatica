using System.Globalization;
using System.Text.Json;
using AlertaFen.Application.Avisos;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.IO.Converters;

namespace AlertaFen.Infrastructure.Fuentes.Senamhi;

/// <summary>Lee una capa de avisos del WFS público de SENAMHI.</summary>
public sealed class DescargaAvisosSenamhi(IHttpClientFactory clientes, string capaId, string capaWfs) : IDescargaAvisos
{
    public const string Cliente = "senamhi";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new GeoJsonConverterFactory() } };

    public string CapaId => capaId;

    public async Task<DateOnly?> FechaPublicadaAsync(CancellationToken ct)
    {
        var r = await PedirAsync("&propertyName=fecha&maxFeatures=1", ct);
        return r.Features.Count == 0 ? null : Fecha(r.Features[0]);
    }

    public async Task<IReadOnlyList<ZonaDescargada>> DescargarAsync(CancellationToken ct)
    {
        var r = await PedirAsync("&propertyName=nivel,fecha,geom", ct);

        // Una respuesta vacía o recortada ocultaría avisos: se descarta y se conserva la copia anterior.
        if (r.Features.Count == 0) throw new InvalidDataException("La capa llegó vacía.");
        if (r.Features.Count != r.TotalFeatures)
            throw new InvalidDataException($"Llegaron {r.Features.Count} de {r.TotalFeatures} zonas.");

        return [.. r.Features.Select(f => new ZonaDescargada(Fecha(f), Nivel(f.Properties.Nivel), Geometria(f.Geometry)))];
    }

    private async Task<Coleccion> PedirAsync(string extra, CancellationToken ct)
    {
        var espacio = capaWfs.Split(':')[0];
        var url = $"{espacio}/ows?service=WFS&version=1.0.0&request=GetFeature&typeName={capaWfs}" +
                  $"&outputFormat=application/json&srsName=EPSG:4326{extra}";
        using var http = await clientes.CreateClient(Cliente).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        http.EnsureSuccessStatusCode();
        await using var cuerpo = await http.Content.ReadAsStreamAsync(ct);
        // GeoServer informa sus errores en XML con HTTP 200: aquí se convierten en JsonException.
        var r = await JsonSerializer.DeserializeAsync<Coleccion>(cuerpo, Json, ct);
        return r?.Features is null ? throw new InvalidDataException("Respuesta sin elementos.") : r;
    }

    // Llega como "2026-12-28Z".
    private static DateOnly Fecha(Elemento f) =>
        DateOnly.ParseExact(f.Properties.Fecha?[..Math.Min(10, f.Properties.Fecha.Length)] ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static int Nivel(string? texto) =>
        texto is not null && int.TryParse(texto.Replace("Nivel", "", StringComparison.OrdinalIgnoreCase).Trim(), out var n) ? n : 0;

    private static Geometry Geometria(Geometry? g)
    {
        if (g is null || g.IsEmpty) throw new InvalidDataException("Hay una zona sin geometría.");
        var valida = g.IsValid ? g : GeometryFixer.Fix(g);
        valida.SRID = 4326;
        return valida;
    }

    private sealed record Coleccion(int TotalFeatures, List<Elemento> Features);
    private sealed record Elemento(Geometry? Geometry, Propiedades Properties);
    private sealed record Propiedades(string? Nivel, string? Fecha);
}
