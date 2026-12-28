using System.Net.Http.Json;
using NetTopologySuite.Geometries;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

public sealed record PuntoArcGis(double X, double Y);
public sealed record ElementoArcGis<T>(T Attributes, PuntoArcGis? Geometry);
public sealed record RespuestaArcGis<T>(List<ElementoArcGis<T>>? Features, bool ExceededTransferLimit, ErrorArcGis? Error);
public sealed record ErrorArcGis(int Code);

internal static class ClienteArcGis
{
    /// <summary>Consulta los elementos que cruzan la geometría. Lanza HttpRequestException ante cualquier error de la fuente.</summary>
    public static async Task<RespuestaArcGis<T>> ConsultarAsync<T>(
        this HttpClient cliente, string ruta, Geometry geometria, double? radioMetros,
        Dictionary<string, string> parametros, CancellationToken ct)
    {
        var (json, tipo) = GeometriaArcGis.Convertir(geometria, radioMetros);

        // POST: la ubicación no queda en URLs ni en registros, y caben polígonos grandes.
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string>(parametros)
        {
            ["geometry"] = json,
            ["geometryType"] = tipo,
            ["inSR"] = "4326",
            ["spatialRel"] = "esriSpatialRelIntersects",
            ["f"] = "json"
        });
        using var http = await cliente.PostAsync($"{ruta}/query", cuerpo, ct);
        http.EnsureSuccessStatusCode();

        var respuesta = await http.Content.ReadFromJsonAsync<RespuestaArcGis<T>>(ct);
        // ArcGIS informa sus errores con HTTP 200.
        if (respuesta?.Error is { } e) throw new HttpRequestException($"ArcGIS respondió con el error {e.Code}.");
        if (respuesta?.Features is null) throw new HttpRequestException("Respuesta de ArcGIS sin elementos.");
        return respuesta;
    }
}
