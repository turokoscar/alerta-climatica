using AlertaFen.Application.Abstracciones;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Avisos;

/// <summary>Responde con la copia local. Un aviso de otro día nunca se presenta como vigente.</summary>
public sealed class FuenteAvisos(
    Capa capa, IAvisosRepositorio repositorio, IOptions<AvisosOpciones> opciones, TimeProvider reloj) : IFuenteCapa
{
    // Colores y severidad según SENAMHI. El nivel 1 (blanco) equivale a no tener aviso.
    private const int SinAviso = 1;
    private static readonly Dictionary<int, string> Etiquetas = new()
    {
        [2] = "Aviso amarillo: moderado",
        [3] = "Aviso naranja: fuerte",
        [4] = "Aviso rojo: extremo"
    };

    public string CapaId => capa.Id;

    public async Task<ResultadoCapa> ConsultarAsync(Geometry geometria, double? precisionMetros, CancellationToken ct)
    {
        var hoy = reloj.Hoy();
        var aviso = await repositorio.ObtenerAsync(capa.Id, hoy, geometria, precisionMetros, ct);
        if (aviso is null) return ResultadoCapa.NoDisponible(capa);

        var antigua = reloj.GetUtcNow() - aviso.VerificadoEn > TimeSpan.FromHours(opciones.Value.HorasMaximasSinVerificar);
        var niveles = aviso.Niveles.Where(Etiquetas.ContainsKey).Distinct().OrderDescending()
            .Select(n => new NivelPeligro(n, Etiquetas[n])).ToList();

        if (niveles.Count > 0)
            return ResultadoCapa.ConDato(capa, niveles, aviso.VerificadoEn, hoy, desactualizado: antigua);

        // Con una copia antigua no se puede afirmar que no haya aviso: pudo salir uno nuevo.
        if (antigua) return ResultadoCapa.NoDisponible(capa);

        var motivo = aviso.Niveles.Any(n => n != SinAviso) ? MotivoSinDato.SinClasificar : MotivoSinDato.SinCruce;
        return ResultadoCapa.SinDato(capa, motivo, aviso.VerificadoEn, hoy);
    }
}
