using AlertaFen.Application.Abstracciones;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Avisos;

/// <summary>Une el aviso de lluvia de 24 horas con los meteorológicos: rige el nivel más alto y se agregan los próximos días.</summary>
public sealed class FuenteLluvia(
    FuenteAvisos diario, IMeteorologicosRepositorio repositorio, IOptions<AvisosOpciones> opciones,
    TimeProvider reloj, ILogger<FuenteLluvia> log) : IFuenteCapa
{
    private static readonly Capa Capa = CatalogoCapas.Lluvia24h;

    public string CapaId => Capa.Id;

    public async Task<ResultadoCapa> ConsultarAsync(Geometry geometria, double? precisionMetros, CancellationToken ct)
    {
        var r = await diario.ConsultarAsync(geometria, precisionMetros, ct);
        try
        {
            var hoy = reloj.Hoy();
            var niveles = await repositorio.NivelesAsync(hoy, geometria, precisionMetros, ct);
            var revisado = await repositorio.RevisadoEnAsync(ct);
            return Unir(r, hoy, niveles, revisado) with
            {
                Proximos = [.. niveles.Where(n => n.Fecha > hoy && FuenteAvisos.Etiquetas.ContainsKey(n.Nivel))
                    .GroupBy(n => n.Fecha).OrderBy(g => g.Key).Select(g => new AvisoProximo(g.Key, g.Max(n => n.Nivel)))]
            };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Fallaron los avisos meteorológicos: {Error}", ex.GetType().Name);
            return r;
        }
    }

    private ResultadoCapa Unir(ResultadoCapa r, DateOnly hoy, IReadOnlyList<NivelEnFecha> todos, DateTimeOffset? revisado)
    {
        var deHoy = todos.Where(n => n.Fecha == hoy).Select(n => n.Nivel).ToList();
        var avisos = deHoy.Where(FuenteAvisos.Etiquetas.ContainsKey).ToList();
        if (avisos.Count > 0)
        {
            var delDiario = r.Niveles.Select(n => n.Codigo).ToList();
            var manda = delDiario.Count == 0 || avisos.Max() >= delDiario.Max();
            return ResultadoCapa.ConDato(Capa, FuenteAvisos.Etiquetar(avisos.Concat(delDiario)),
                (manda ? revisado : r.ObtenidoEn) ?? reloj.GetUtcNow(), manda ? hoy : r.FechaDato,
                desactualizado: !manda && r.Estado == EstadoDato.Desactualizado);
        }

        // Sin el diario, basta haber revisado hace poco todos los meteorológicos y conocer sus niveles.
        var reciente = reloj.GetUtcNow() - revisado <= TimeSpan.FromHours(opciones.Value.HorasMaximasSinVerificar);
        return r.Estado == EstadoDato.NoDisponible && reciente && deHoy.All(n => n == FuenteAvisos.SinAviso)
            ? ResultadoCapa.SinDato(Capa, MotivoSinDato.SinCruce, revisado!.Value, hoy)
            : r;
    }
}
