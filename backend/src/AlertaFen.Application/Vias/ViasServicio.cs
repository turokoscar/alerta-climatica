using AlertaFen.Application.Consultas;
using AlertaFen.Application.Errores;
using Microsoft.Extensions.Logging;

namespace AlertaFen.Application.Vias;

public sealed record ViasRespuesta(int RadioKm, DateTimeOffset ObtenidoEn, bool Desactualizado, IReadOnlyList<ViaCercana> Emergencias);

/// <param name="DistanciaMetros">En línea recta; 0 si está dentro de la zona consultada.</param>
public sealed record ViaCercana(Paso Paso, string Tipo, string Ruta, string? Sector, DateOnly? Fecha, int DistanciaMetros);

public interface IViasServicio
{
    Task<ViasRespuesta> CercanasAsync(ConsultaPeticion peticion, CancellationToken ct);
    Task<EmergenciasViales> TodasAsync(CancellationToken ct);
}

public sealed class ViasServicio(ValidadorLugar validador, IFuenteVias fuente, ILogger<ViasServicio> log) : IViasServicio
{
    /// <summary>Las carreteras importan más lejos que otros peligros: por ellas se llega o se sale.</summary>
    private const int RadioKm = 20;

    public async Task<ViasRespuesta> CercanasAsync(ConsultaPeticion peticion, CancellationToken ct)
    {
        var geometria = await validador.ValidarAsync(peticion, ct);
        var todas = await TodasAsync(ct);
        var cercanas = todas.Lista
            .Select(e => new ViaCercana(e.Paso, e.Tipo, e.Ruta, e.Sector, e.Fecha, (int)Math.Round(Distancia.Metros(geometria, e.Lon, e.Lat))))
            .Where(e => e.DistanciaMetros <= RadioKm * 1000)
            // Primero las cerradas: no deben quedar ocultas entre las demás.
            .OrderBy(e => e.Paso != Paso.Interrumpido).ThenBy(e => e.DistanciaMetros);
        return new(RadioKm, todas.ObtenidoEn, todas.Desactualizado, [.. cercanas]);
    }

    public async Task<EmergenciasViales> TodasAsync(CancellationToken ct)
    {
        try
        {
            return await fuente.ObtenerAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Fallaron las emergencias viales: {Error}", ex.GetType().Name);
            throw new FuenteNoDisponibleException("Provías Nacional no respondió.");
        }
    }
}
