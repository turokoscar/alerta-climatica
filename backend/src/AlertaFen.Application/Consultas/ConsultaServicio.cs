using AlertaFen.Application.Abstracciones;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Consultas;

public interface IConsultaServicio
{
    Task<ConsultaRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct);
}

public sealed class ConsultaServicio(
    ValidadorLugar validador,
    ITerritorioRepositorio territorio,
    IEnumerable<IFuenteCapa> fuentes,
    TimeProvider reloj,
    ILogger<ConsultaServicio> log) : IConsultaServicio
{
    public const string Advertencia =
        "Resultado referencial. No reemplaza una evaluación técnica ni los avisos oficiales. " +
        "La falta de aviso o de dato no significa que no haya peligro.";

    public async Task<ConsultaRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct)
    {
        var geometria = await validador.ValidarAsync(peticion, ct);

        var lugar = await UbicarAsync(peticion.Ubigeo, geometria, ct);

        var porCapa = fuentes.ToDictionary(f => f.CapaId);
        var resultados = await Task.WhenAll(CatalogoCapas.Todas.Where(c => peticion.Tipo is null || c.Tipo == peticion.Tipo).Select(
            capa => ConsultarCapaAsync(capa, porCapa.GetValueOrDefault(capa.Id), geometria, peticion.PrecisionMetros, ct)));

        return new ConsultaRespuesta(reloj.GetUtcNow(), Advertencia, lugar, [.. resultados.Select(ResultadoDto.Desde)]);
    }

    // Sin el nombre del lugar, los avisos siguen siendo útiles.
    private async Task<Lugar?> UbicarAsync(string? ubigeo, Geometry geometria, CancellationToken ct)
    {
        try
        {
            if (ubigeo is null) return await territorio.UbicarAsync(geometria, ct);
            return await territorio.DistritoAsync(ubigeo, ct) is { } d ? new(d.Nombre, d.Provincia, d.Departamento, Otros: false) : null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Falló el nombre del lugar: {Error}", ex.GetType().Name);
            return null;
        }
    }

    // La falla de una fuente no debe impedir que se muestren las demás.
    private async Task<ResultadoCapa> ConsultarCapaAsync(
        Capa capa, IFuenteCapa? fuente, Geometry geometria, double? precision, CancellationToken ct)
    {
        if (fuente is null) return ResultadoCapa.NoDisponible(capa);
        try
        {
            return await fuente.ConsultarAsync(geometria, precision, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Solo el tipo: el mensaje podría incluir la URL con las coordenadas del usuario.
            log.LogWarning("Falló la capa {Capa}: {Error}", capa.Id, ex.GetType().Name);
            return ResultadoCapa.NoDisponible(capa);
        }
    }
}
