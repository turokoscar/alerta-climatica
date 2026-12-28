using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Errores;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Consultas;

public interface IConsultaServicio
{
    Task<ConsultaRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct);
}

public sealed class ConsultaServicio(
    ITerritorioRepositorio territorio,
    IEnumerable<IFuenteCapa> fuentes,
    IOptions<ConsultaOpciones> opciones,
    TimeProvider reloj,
    ILogger<ConsultaServicio> log) : IConsultaServicio
{
    public const string Advertencia =
        "Resultado referencial. No reemplaza una evaluación técnica ni los avisos oficiales. " +
        "La falta de aviso o de dato no significa que no haya peligro.";

    private readonly ConsultaOpciones _opciones = opciones.Value;

    public async Task<ConsultaRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct)
    {
        var geometria = Validar(peticion);

        var evaluacion = await territorio.EvaluarAsync(geometria, ct)
            ?? throw new ServicioNoListoException("Falta cargar el límite nacional.");

        if (!evaluacion.DentroDelPeru)
            throw new SolicitudInvalidaException("fuera_del_peru", "El lugar debe estar dentro del Perú.");
        if (evaluacion.AreaKm2 > _opciones.MaximoAreaKm2)
            throw new SolicitudInvalidaException("area_excesiva",
                $"El área es muy grande. El máximo es {_opciones.MaximoAreaKm2:0} km².");

        var porCapa = fuentes.ToDictionary(f => f.CapaId);
        var resultados = await Task.WhenAll(CatalogoCapas.Todas.Select(
            capa => ConsultarCapaAsync(capa, porCapa.GetValueOrDefault(capa.Id), geometria, peticion.PrecisionMetros, ct)));

        return new ConsultaRespuesta(reloj.GetUtcNow(), Advertencia, [.. resultados.Select(ResultadoDto.Desde)]);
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

    private Geometry Validar(ConsultaPeticion peticion)
    {
        var g = peticion.Geometria;
        if (g is not (Point or Polygon) || g.IsEmpty)
            throw new SolicitudInvalidaException("geometria_no_admitida", "Envía un punto o un polígono.");
        if (g.NumPoints > _opciones.MaximoVertices)
            throw new SolicitudInvalidaException("demasiados_vertices",
                $"El polígono admite hasta {_opciones.MaximoVertices} vértices.");
        if (g.Coordinates.Any(c => !(Math.Abs(c.X) <= 180 && Math.Abs(c.Y) <= 90)))
            throw new SolicitudInvalidaException("coordenadas_invalidas", "Las coordenadas no son válidas.");
        if (!g.IsValid)
            throw new SolicitudInvalidaException("poligono_invalido", "Las líneas del polígono se cruzan.");
        if (peticion.PrecisionMetros is { } p && !(p >= 0 && p <= _opciones.MaximaPrecisionMetros))
            throw new SolicitudInvalidaException("precision_invalida",
                "La ubicación es muy imprecisa. Marca el punto en el mapa.");

        var copia = g.Copy();
        copia.SRID = 4326;
        return copia;
    }
}
