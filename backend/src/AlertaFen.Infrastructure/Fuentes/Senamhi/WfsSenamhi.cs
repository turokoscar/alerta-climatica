using System.Text.Json;
using System.Text.Json.Serialization;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.IO.Converters;

namespace AlertaFen.Infrastructure.Fuentes.Senamhi;

/// <summary>Lectura del servicio de mapas (WFS) público de SENAMHI.</summary>
internal static class WfsSenamhi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new GeoJsonConverterFactory() } };

    public static async Task<Coleccion> PedirAsync(HttpClient cliente, string capa, string extra, CancellationToken ct)
    {
        var url = $"{capa.Split(':')[0]}/ows?service=WFS&version=1.0.0&request=GetFeature&typeName={capa}" +
                  $"&outputFormat=application/json&srsName=EPSG:4326{extra}";
        using var http = await cliente.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        http.EnsureSuccessStatusCode();
        await using var cuerpo = await http.Content.ReadAsStreamAsync(ct);
        // GeoServer informa sus errores en XML con HTTP 200: aquí se convierten en JsonException.
        var r = await JsonSerializer.DeserializeAsync<Coleccion>(cuerpo, Json, ct);
        return r?.Features is null ? throw new InvalidDataException("Respuesta sin elementos.") : r;
    }

    /// <summary>Una respuesta vacía o recortada ocultaría avisos: se descarta y se conserva la copia anterior.</summary>
    public static async Task<Coleccion> PedirCompletaAsync(HttpClient cliente, string capa, string extra, CancellationToken ct)
    {
        var r = await PedirAsync(cliente, capa, extra, ct);
        if (r.Features.Count == 0) throw new InvalidDataException("La capa llegó vacía.");
        return r.Features.Count == r.TotalFeatures ? r
            : throw new InvalidDataException($"Llegaron {r.Features.Count} de {r.TotalFeatures} zonas.");
    }

    internal sealed record Coleccion(int TotalFeatures, List<Elemento> Features);

    internal sealed record Elemento(Geometry? Geometry, Propiedades Properties)
    {
        public int Nivel => Properties.Nivel is { } t &&
            int.TryParse(t.Replace("Nivel", "", StringComparison.OrdinalIgnoreCase).Trim(), out var n) ? n : 0;

        public Geometry Zona()
        {
            if (Geometry is null || Geometry.IsEmpty) throw new InvalidDataException("Hay una zona sin geometría.");
            var valida = Geometry.IsValid ? Geometry : GeometryFixer.Fix(Geometry);
            valida.SRID = 4326;
            return valida;
        }
    }

    internal sealed record Propiedades(
        string? Nivel, string? Fecha, int? Pub,
        [property: JsonPropertyName("cod_fen")] string? CodigoFenomeno,
        [property: JsonPropertyName("fech_ini")] DateTimeOffset? Inicio);
}
