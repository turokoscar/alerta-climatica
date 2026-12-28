using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using AlertaFen.Application.Clima;
using Microsoft.Extensions.Caching.Memory;

namespace AlertaFen.Infrastructure.Fuentes.OpenMeteo;

/// <summary>Pronóstico de Open-Meteo (CC BY 4.0, uso no comercial). Se registra una sola vez, por su copia en memoria.</summary>
public sealed class FuenteOpenMeteo(IHttpClientFactory clientes) : IFuenteClima, IDisposable
{
    public const string Cliente = "open-meteo";

    private const string Datos =
        "daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum" +
        "&hourly=weather_code,temperature_2m,precipitation&timezone=America%2FLima&forecast_days=2";

    private readonly MemoryCache _copias = new(new MemoryCacheOptions { SizeLimit = 5000 });

    public async Task<Pronostico> ObtenerAsync(double latitud, double longitud, CancellationToken ct)
    {
        var url = FormattableString.Invariant($"v1/forecast?latitude={latitud:0.00}&longitude={longitud:0.00}&{Datos}");
        if (_copias.TryGetValue(url, out Pronostico? copia)) return copia!;

        var r = await clientes.CreateClient(Cliente).GetFromJsonAsync<Respuesta>(url, ct)
            ?? throw new InvalidDataException("Respuesta vacía.");
        var pronostico = new Pronostico(
            [.. r.Dias.Fecha.Select((f, i) => new PronosticoDia(
                f, r.Dias.Maxima[i], r.Dias.Minima[i], r.Dias.Lluvia[i], ACielo(r.Dias.Codigo[i])))],
            [.. r.Horas.Hora.Select((h, i) => new PronosticoHora(
                DateTime.Parse(h, CultureInfo.InvariantCulture), r.Horas.Temperatura[i], r.Horas.Lluvia[i], ACielo(r.Horas.Codigo[i])))]);
        _copias.Set(url, pronostico, new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
        });
        return pronostico;
    }

    public void Dispose() => _copias.Dispose();

    /// <summary>Códigos WMO 4677 que usa Open-Meteo.</summary>
    public static Cielo ACielo(int codigo) => codigo switch
    {
        0 or 1 => Cielo.Despejado,
        2 => Cielo.Parcial,
        3 => Cielo.Nublado,
        45 or 48 => Cielo.Niebla,
        >= 51 and <= 57 => Cielo.Llovizna,
        >= 61 and <= 67 or >= 80 and <= 82 => Cielo.Lluvia,
        >= 71 and <= 77 or 85 or 86 => Cielo.Nieve,
        >= 95 and <= 99 => Cielo.Tormenta,
        _ => throw new InvalidDataException($"Código de clima desconocido: {codigo}.")
    };

    private sealed record Respuesta(
        [property: JsonPropertyName("daily")] Diario Dias, [property: JsonPropertyName("hourly")] Horario Horas);

    private sealed record Diario(
        [property: JsonPropertyName("time")] DateOnly[] Fecha,
        [property: JsonPropertyName("weather_code")] int[] Codigo,
        [property: JsonPropertyName("temperature_2m_max")] double[] Maxima,
        [property: JsonPropertyName("temperature_2m_min")] double[] Minima,
        [property: JsonPropertyName("precipitation_sum")] double[] Lluvia);

    private sealed record Horario(
        [property: JsonPropertyName("time")] string[] Hora,
        [property: JsonPropertyName("weather_code")] int[] Codigo,
        [property: JsonPropertyName("temperature_2m")] double[] Temperatura,
        [property: JsonPropertyName("precipitation")] double[] Lluvia);
}
