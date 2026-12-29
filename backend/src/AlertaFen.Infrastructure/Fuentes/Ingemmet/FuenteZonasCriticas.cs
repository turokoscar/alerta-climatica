using System.Text.Json.Serialization;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Consultas;
using AlertaFen.Domain.Capas;
using NetTopologySuite.Geometries;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

/// <summary>Zonas críticas ante El Niño inventariadas por INGEMMET cerca del lugar consultado.</summary>
public sealed class FuenteZonasCriticas(
    IHttpClientFactory clientes, TimeProvider reloj, IngemmetOpciones opciones) : IFuenteCapa
{
    public const string Cliente = "ingemmet-zonas-criticas";
    private const int MaximoLugares = 10;

    private static readonly Capa Capa = CatalogoCapas.ZonasCriticas;

    public string CapaId => Capa.Id;

    public async Task<ResultadoCapa> ConsultarAsync(Geometry geometria, double? precisionMetros, CancellationToken ct)
    {
        var parametros = new Dictionary<string, string>
        {
            ["outFields"] = "PARAJE,TIPO_PELIG,DISTRITO",
            ["returnGeometry"] = "true",
            ["outSR"] = "4326"
        };
        var radio = opciones.RadioZonasCriticasMetros + (precisionMetros ?? 0);
        if (geometria is not Point)
        {
            parametros["distance"] = radio.ToString(System.Globalization.CultureInfo.InvariantCulture);
            parametros["units"] = "esriSRUnit_Meter";
        }

        var respuesta = await clientes.CreateClient(Cliente)
            .ConsultarAsync<Atributos>(opciones.UrlZonasCriticas, geometria, radio, parametros, ct);

        var lugares = respuesta.Features!
            .Where(f => f.Geometry is not null)
            .Select(f => new LugarCercano(
                Texto(f.Attributes.Paraje) ?? "Lugar sin nombre",
                Texto(f.Attributes.Peligro) ?? "Peligro no especificado",
                Texto(f.Attributes.Distrito),
                (int)Math.Round(Distancia.Metros(geometria, f.Geometry!.X, f.Geometry.Y))))
            .OrderBy(l => l.DistanciaMetros)
            .ToList();

        var ahora = reloj.GetUtcNow();
        return lugares.Count == 0
            ? ResultadoCapa.SinDato(Capa, MotivoSinDato.SinCruce, ahora)
            : ResultadoCapa.ConLugares(Capa, [.. lugares.Take(MaximoLugares)], ahora,
                completo: !respuesta.ExceededTransferLimit && lugares.Count <= MaximoLugares);
    }

    private static string? Texto(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private sealed record Atributos(
        [property: JsonPropertyName("PARAJE")] string? Paraje,
        [property: JsonPropertyName("TIPO_PELIG")] string? Peligro,
        [property: JsonPropertyName("DISTRITO")] string? Distrito);
}
