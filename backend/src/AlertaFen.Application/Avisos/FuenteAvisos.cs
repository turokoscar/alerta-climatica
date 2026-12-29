using AlertaFen.Application.Abstracciones;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Avisos;

/// <summary>Responde con la copia local. Mientras SENAMHI no publique el nuevo, vale el último.</summary>
public sealed class FuenteAvisos(
    Capa capa, IAvisosRepositorio repositorio, IOptions<AvisosOpciones> opciones, TimeProvider reloj) : IFuenteCapa
{
    // Colores y severidad según SENAMHI. El nivel 1 (blanco) equivale a no tener aviso.
    internal const int SinAviso = 1;
    internal static readonly Dictionary<int, string> Etiquetas = new()
    {
        [2] = "Aviso amarillo: moderado",
        [3] = "Aviso naranja: fuerte",
        [4] = "Aviso rojo: extremo"
    };

    public string CapaId => capa.Id;

    public async Task<ResultadoCapa> ConsultarAsync(Geometry geometria, double? precisionMetros, CancellationToken ct)
    {
        foreach (var fecha in reloj.FechasUtiles(capa.Id))
            if (await repositorio.ObtenerAsync(capa.Id, fecha, geometria, precisionMetros, ct) is { } aviso)
                return Leer(aviso, fecha);
        return ResultadoCapa.NoDisponible(capa);
    }

    private ResultadoCapa Leer(AvisoEnLugar aviso, DateOnly fecha)
    {

        var antigua = reloj.GetUtcNow() - aviso.VerificadoEn > TimeSpan.FromHours(opciones.Value.HorasMaximasSinVerificar);
        var niveles = Etiquetar(aviso.Niveles);

        if (niveles.Count > 0)
            return ResultadoCapa.ConDato(capa, niveles, aviso.VerificadoEn, fecha, desactualizado: antigua);

        // Con una copia antigua no se puede afirmar que no haya aviso: pudo salir uno nuevo.
        if (antigua) return ResultadoCapa.NoDisponible(capa);

        var motivo = aviso.Niveles.Any(n => n != SinAviso) ? MotivoSinDato.SinClasificar : MotivoSinDato.SinCruce;
        return ResultadoCapa.SinDato(capa, motivo, aviso.VerificadoEn, fecha);
    }

    /// <summary>Descarta los niveles que no son aviso y pone primero el más grave.</summary>
    internal static List<NivelPeligro> Etiquetar(IEnumerable<int> niveles) =>
        [.. niveles.Where(Etiquetas.ContainsKey).Distinct().OrderDescending().Select(n => new NivelPeligro(n, Etiquetas[n]))];
}
