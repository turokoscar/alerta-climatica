using System.Net.Http.Json;
using AlertaFen.Application.Rios;
using Microsoft.Extensions.Logging;

namespace AlertaFen.Infrastructure.Fuentes.Senamhi;

/// <summary>
/// Avisos hidrológicos de la API de SENAMHI, guardados en memoria: al reiniciar se piden de nuevo en segundos.
/// La cuenta admite 1000 consultas al día, así que el detalle de cada aviso, que no cambia, se pide una sola vez.
/// </summary>
public sealed class RiosSenamhi(IHttpClientFactory clientes, TimeProvider reloj, ILogger<RiosSenamhi> log) : ICopiaRios
{
    public const string Cliente = "senamhi-api";
    private static readonly TimeSpan HoraPeru = TimeSpan.FromHours(-5);

    private readonly Dictionary<int, Detalle> _detalles = [];
    private volatile CopiaRios? _actual;

    public CopiaRios? Actual => _actual;

    /// <summary>No admite llamadas simultáneas: solo la usa <see cref="TrabajadorRios"/>.</summary>
    public async Task ActualizarAsync(CancellationToken ct)
    {
        var lista = await PedirAsync<Aviso[]>("hydrological-warnings/active", ct);
        foreach (var id in _detalles.Keys.Except(lista.Select(a => a.Id)).ToList()) _detalles.Remove(id);

        var avisos = new List<AvisoRio>();
        foreach (var a in lista)
        {
            if (a.Station is not { Latitude: { } lat, Longitude: { } lon } || a.Level?.Code is not (>= 2 and <= 4) || a.WaterBody is null)
            {
                log.LogWarning("Aviso de río {Id} con datos incompletos: no se muestra.", a.Id);
                continue;
            }
            var d = await DetalleAsync(a.Id, ct);
            // "descending": aviso por río muy bajo, no por crecida.
            if (d?.Trend == "descending") continue;
            avisos.Add(new(a.Id, a.WaterBody.Trim(), a.Level.Code, Hora(a.StartDate), Hora(a.EndDate),
                d?.LastReading is { } l ? Hora(l.Date) : null, new(a.Station.Name.Trim(), lat, lon),
                [.. (d?.PopulationCenters ?? []).Where(p => p.Latitude is not null && p.Longitude is not null)
                    .Select(p => new Sitio(p.Name.Trim(), p.Latitude!.Value, p.Longitude!.Value))]));
        }
        _actual = new(reloj.GetUtcNow(), avisos);
    }

    // Sin el detalle el aviso se muestra igual, solo con su estación; se vuelve a pedir en la próxima revisión.
    private async Task<Detalle?> DetalleAsync(int id, CancellationToken ct)
    {
        if (_detalles.TryGetValue(id, out var d)) return d;
        try
        {
            return _detalles[id] = await PedirAsync<Detalle>($"hydrological-warnings/{id}", ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("No se pudo leer el detalle del aviso de río {Id}: {Tipo}", id, ex.GetType().Name);
            return null;
        }
    }

    private async Task<T> PedirAsync<T>(string ruta, CancellationToken ct) where T : class
    {
        var sobre = await clientes.CreateClient(Cliente).GetFromJsonAsync<Sobre<T>>(ruta, ct);
        return sobre is { Status: true, Data: { } datos } ? datos : throw new InvalidDataException("Respuesta sin datos.");
    }

    // SENAMHI envía la hora del Perú sin zona.
    private static DateTimeOffset Hora(DateTime d) => new(DateTime.SpecifyKind(d, DateTimeKind.Unspecified), HoraPeru);

    private sealed record Sobre<T>(bool Status, T? Data);
    private sealed record Aviso(int Id, string? WaterBody, NivelApi? Level, Estacion? Station, DateTime StartDate, DateTime EndDate);
    private sealed record NivelApi(int Code);
    private sealed record Estacion(string Name, double? Latitude, double? Longitude);
    private sealed record Detalle(string? Trend, Lectura? LastReading, Poblado[]? PopulationCenters);
    private sealed record Lectura(DateTime Date);
    private sealed record Poblado(string Name, double? Latitude, double? Longitude);
}
