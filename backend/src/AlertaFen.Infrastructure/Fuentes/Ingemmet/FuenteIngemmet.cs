using System.Text.Json.Serialization;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Domain.Capas;
using NetTopologySuite.Geometries;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

/// <summary>Consulta en línea una capa de susceptibilidad de INGEMMET.</summary>
public sealed class FuenteIngemmet(
    IHttpClientFactory clientes, TimeProvider reloj, Capa capa, string ruta,
    IReadOnlyDictionary<int, string> niveles) : IFuenteCapa
{
    public const string Cliente = "ingemmet";

    // Etiquetas de la leyenda oficial de cada servicio.
    public static readonly IReadOnlyDictionary<int, string> NivelesInundacion =
        new Dictionary<int, string> { [2] = "Bajo", [3] = "Medio", [4] = "Alto" };

    public static readonly IReadOnlyDictionary<int, string> NivelesMovimientosMasa =
        new Dictionary<int, string> { [1] = "Muy baja", [2] = "Baja", [3] = "Media", [4] = "Alta", [5] = "Muy alta" };

    public string CapaId => capa.Id;

    public async Task<ResultadoCapa> ConsultarAsync(Geometry geometria, double? precisionMetros, CancellationToken ct)
    {
        var respuesta = await clientes.CreateClient(Cliente).ConsultarAsync<Atributos>(ruta, geometria, precisionMetros, new()
        {
            ["outFields"] = "GRIDCODE",
            ["returnDistinctValues"] = "true",
            ["returnGeometry"] = "false"
        }, ct);

        var ahora = reloj.GetUtcNow();
        var codigos = respuesta.Features!.Select(f => f.Attributes.GridCode).Distinct().ToList();
        if (codigos.Count == 0) return ResultadoCapa.SinDato(capa, MotivoSinDato.NoDeterminado, ahora);

        var conocidos = codigos.OfType<int>().Where(niveles.ContainsKey).OrderDescending()
            .Select(c => new NivelPeligro(c, niveles[c])).ToList();
        if (conocidos.Count == 0) return ResultadoCapa.SinDato(capa, MotivoSinDato.SinClasificar, ahora);

        return ResultadoCapa.ConDato(capa, conocidos, ahora, completo: !respuesta.ExceededTransferLimit);
    }

    private sealed record Atributos([property: JsonPropertyName("GRIDCODE")] int? GridCode);
}
