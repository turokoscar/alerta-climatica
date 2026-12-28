using AlertaFen.Application.Consultas;
using AlertaFen.Application.Errores;
using Microsoft.Extensions.Logging;

namespace AlertaFen.Application.Clima;

public sealed record ClimaRespuesta(
    DateOnly Fecha, int Maxima, int Minima, double LluviaMm, Cielo Cielo, IReadOnlyList<TramoDto> Tramos);

/// <param name="Desde">Hora del Perú, de 0 a 23.</param>
public sealed record TramoDto(int Desde, int Hasta, int Temperatura, double LluviaMm, Cielo Cielo);

public interface IClimaServicio
{
    Task<ClimaRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct);
}

public sealed class ClimaServicio(
    ValidadorLugar validador, IFuenteClima fuente, TimeProvider reloj, ILogger<ClimaServicio> log) : IClimaServicio
{
    private const int Tramos = 3;
    private const int HorasPorTramo = 3;
    private static readonly TimeSpan HoraPeru = TimeSpan.FromHours(-5);

    public async Task<ClimaRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct)
    {
        var geometria = await validador.ValidarAsync(peticion, ct);
        var punto = geometria.InteriorPoint;
        try
        {
            // 0,01° es cerca de 1 km: basta para el clima y no revela la ubicación exacta.
            var p = await fuente.ObtenerAsync(Math.Round(punto.Y, 2), Math.Round(punto.X, 2), ct);
            return Resumir(p, reloj.GetUtcNow().ToOffset(HoraPeru).DateTime);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Solo el tipo: el mensaje podría incluir la URL con las coordenadas.
            log.LogWarning("Falló el clima: {Error}", ex.GetType().Name);
            throw new FuenteNoDisponibleException("No pudimos traer el clima.");
        }
    }

    private static ClimaRespuesta Resumir(Pronostico p, DateTime ahora)
    {
        var hoy = p.Dias.Single(d => d.Fecha == DateOnly.FromDateTime(ahora));
        var inicio = ahora.Date.AddHours(ahora.Hour);
        var tramos = Enumerable.Range(0, Tramos).Select(i =>
        {
            var desde = inicio.AddHours(i * HorasPorTramo);
            var hasta = desde.AddHours(HorasPorTramo);
            var horas = p.Horas.Where(h => h.Hora > desde && h.Hora <= hasta).ToList();
            if (horas.Count != HorasPorTramo) throw new InvalidDataException("El pronóstico está incompleto.");
            return new TramoDto(desde.Hour, hasta.Hour, Entero(horas.Average(h => h.Temperatura)),
                Math.Round(horas.Sum(h => h.LluviaMm), 1), horas.Max(h => h.Cielo));
        });
        return new(hoy.Fecha, Entero(hoy.Maxima), Entero(hoy.Minima), Math.Round(hoy.LluviaMm, 1), hoy.Cielo, [.. tramos]);
    }

    private static int Entero(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}
