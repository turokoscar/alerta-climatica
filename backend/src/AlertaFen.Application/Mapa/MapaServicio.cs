using AlertaFen.Application.Avisos;
using AlertaFen.Application.Errores;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Logging;

namespace AlertaFen.Application.Mapa;

public interface IMapaServicio
{
    Task<IReadOnlyList<FormaAviso>> AvisoAsync(string capaId, Cuadro cuadro, CancellationToken ct);
    Task<byte[]?> TerrenoAsync(string capaId, Cuadro cuadro, CancellationToken ct);
    Task<IReadOnlyList<LugarCritico>> LugaresCriticosAsync(CancellationToken ct);
}

public sealed class MapaServicio(
    IMapaAvisos avisos, IMapaTerreno terreno, TimeProvider reloj, ILogger<MapaServicio> log) : IMapaServicio
{
    public async Task<IReadOnlyList<FormaAviso>> AvisoAsync(string capaId, Cuadro cuadro, CancellationToken ct)
    {
        IReadOnlyList<FormaAviso>? formas = null;
        foreach (var fecha in reloj.FechasUtiles(capaId))
            if ((formas = await avisos.ObtenerAsync(capaId, fecha, cuadro, ct)) is not null) break;

        // El mapa sigue la regla de la consulta: el nivel más alto se pinta encima.
        if (capaId == CatalogoCapas.Lluvia24h.Id && await avisos.MeteorologicosAsync(reloj.Hoy(), cuadro, ct) is { } meteo)
            formas = [.. (formas ?? []).Concat(meteo).OrderBy(f => f.Nivel)];
        if (formas is not null) return formas;
        // Sin copia utilizable se informa la falla: un mapa vacío se leería como "no hay aviso".
        throw new FuenteNoDisponibleException("No tenemos un aviso reciente.");
    }

    public Task<byte[]?> TerrenoAsync(string capaId, Cuadro cuadro, CancellationToken ct) =>
        Intentar(() => terreno.ImagenAsync(capaId, cuadro, ct), ct);

    public Task<IReadOnlyList<LugarCritico>> LugaresCriticosAsync(CancellationToken ct) =>
        Intentar(() => terreno.LugaresCriticosAsync(ct), ct);

    private async Task<T> Intentar<T>(Func<Task<T>> accion, CancellationToken ct)
    {
        try
        {
            return await accion();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Falló una capa del mapa: {Error}", ex.GetType().Name);
            throw new FuenteNoDisponibleException("INGEMMET no devolvió esta capa.");
        }
    }
}
