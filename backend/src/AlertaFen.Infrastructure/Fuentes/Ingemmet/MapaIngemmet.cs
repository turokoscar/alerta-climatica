using System.Net.Http.Json;
using System.Text.Json.Serialization;
using AlertaFen.Application.Mapa;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Caching.Memory;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

/// <summary>Imágenes y lugares para pintar el mapa. Se registra una sola vez, por su copia en memoria.</summary>
public sealed class MapaIngemmet(IHttpClientFactory clientes, IngemmetOpciones opciones) : IMapaTerreno, IDisposable
{
    public const string Cliente = "ingemmet-mapa";
    private const double MediaVuelta = 20037508.342789244;
    private const string ClaveLugares = "lugares";

    private readonly MemoryCache _copias = new(new MemoryCacheOptions { SizeLimit = 96 * 1024 * 1024 });

    public async Task<byte[]?> ImagenAsync(string capaId, Cuadro c, CancellationToken ct)
    {
        var ruta = capaId == CatalogoCapas.InundacionFluvial.Id ? opciones.RutaInundacion
            : capaId == CatalogoCapas.MovimientosMasa.Id ? opciones.RutaMovimientosMasa
            : null;
        if (ruta is null) return null;
        if (_copias.TryGetValue((ruta, c), out byte[]? copia)) return copia;

        var corte = ruta.LastIndexOf('/');
        var lado = 2 * MediaVuelta / (1 << c.Z);
        var (oeste, norte) = (-MediaVuelta + c.X * lado, MediaVuelta - c.Y * lado);
        var url = FormattableString.Invariant(
            $"{opciones.UrlBase}{ruta[..corte]}/export?bbox={oeste},{norte - lado},{oeste + lado},{norte}&bboxSR=3857&imageSR=3857&size=256,256&format=png32&transparent=true&layers=show:{ruta[(corte + 1)..]}&f=image");

        using var r = await clientes.CreateClient(Cliente).GetAsync(url, ct);
        r.EnsureSuccessStatusCode();
        // ArcGIS informa sus errores con HTTP 200 y un JSON.
        if (r.Content.Headers.ContentType?.MediaType != "image/png") throw new HttpRequestException("La respuesta no es una imagen.");
        return Guardar((ruta, c), await r.Content.ReadAsByteArrayAsync(ct), b => b.Length, TimeSpan.FromDays(7));
    }

    public async Task<IReadOnlyList<LugarCritico>> LugaresCriticosAsync(CancellationToken ct)
    {
        if (_copias.TryGetValue(ClaveLugares, out List<LugarCritico>? copia)) return copia!;

        var lugares = new List<LugarCritico>();
        Respuesta? r;
        do
        {
            r = await clientes.CreateClient(Cliente).GetFromJsonAsync<Respuesta>(
                $"{opciones.UrlZonasCriticas}/query?where=1%3D1&outFields=PARAJE,TIPO_PELIG,DISTRITO&outSR=4326" +
                $"&orderByFields=OBJECTID&resultOffset={lugares.Count}&f=json", ct);
            if (r?.Features is not { Count: > 0 }) throw new HttpRequestException("Respuesta de ArcGIS sin elementos.");
            lugares.AddRange(r.Features.Select(f => new LugarCritico(
                Math.Round(f.Geometry?.Y ?? 0, 5), Math.Round(f.Geometry?.X ?? 0, 5),
                Texto(f.Attributes.Paraje) ?? "Lugar sin nombre", Texto(f.Attributes.Peligro) ?? "Peligro no especificado",
                Texto(f.Attributes.Distrito))));
        } while (r.ExceededTransferLimit);

        lugares.RemoveAll(l => l is { Lat: 0, Lon: 0 });
        return Guardar(ClaveLugares, lugares, l => l.Count * 200, TimeSpan.FromHours(12));
    }

    public void Dispose() => _copias.Dispose();

    private T Guardar<T>(object clave, T valor, Func<T, long> tamano, TimeSpan duracion) =>
        _copias.Set(clave, valor, new MemoryCacheEntryOptions { Size = tamano(valor), AbsoluteExpirationRelativeToNow = duracion });

    private static string? Texto(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private sealed record Respuesta(List<ElementoArcGis<Atributos>>? Features, bool ExceededTransferLimit);

    private sealed record Atributos(
        [property: JsonPropertyName("PARAJE")] string? Paraje,
        [property: JsonPropertyName("TIPO_PELIG")] string? Peligro,
        [property: JsonPropertyName("DISTRITO")] string? Distrito);
}
