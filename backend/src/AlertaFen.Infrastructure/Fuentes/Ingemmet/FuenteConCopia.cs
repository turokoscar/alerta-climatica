using System.Threading.Channels;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Application.Mapa;
using AlertaFen.Domain.Capas;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

/// <summary>Consulta a INGEMMET y, si falla, responde con los cuadros del mapa guardados antes.</summary>
public sealed class FuenteConCopia(
    IFuenteCapa enLinea, Capa capa, IReadOnlyDictionary<int, string> niveles, IReadOnlyDictionary<int, (byte, byte, byte)> colores,
    ICopiaTerreno copia, ColaTerreno cola, TimeProvider reloj, ILogger<FuenteConCopia> log) : IFuenteCapa
{
    private const int MaximoCuadros = 64;
    /// <summary>Si ya hay copia, no tiene sentido hacer esperar más a la persona.</summary>
    private static readonly TimeSpan EsperaConCopia = TimeSpan.FromSeconds(6);

    // Leídos del mapa y comparados con la consulta oficial en 80 lugares el 29/12/2026.
    public static readonly IReadOnlyDictionary<int, (byte, byte, byte)> ColoresInundacion =
        new Dictionary<int, (byte, byte, byte)> { [2] = (198, 226, 178), [3] = (254, 255, 220), [4] = (255, 127, 127) };

    public static readonly IReadOnlyDictionary<int, (byte, byte, byte)> ColoresMovimientosMasa =
        new Dictionary<int, (byte, byte, byte)>
        {
            [1] = (0, 98, 0), [2] = (123, 171, 0), [3] = (255, 255, 0), [4] = (255, 153, 0), [5] = (255, 34, 0)
        };

    public string CapaId => capa.Id;

    public async Task<ResultadoCapa> ConsultarAsync(Geometry geometria, double? precisionMetros, CancellationToken ct)
    {
        var lector = new LectorCuadros(geometria, precisionMetros);
        if (lector.Cuadros.Count > MaximoCuadros) return await enLinea.ConsultarAsync(geometria, precisionMetros, ct);

        var guardados = await LeerAsync(lector.Cuadros, ct);
        var completa = lector.Cuadros.All(guardados.ContainsKey);
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (completa) limite.CancelAfter(EsperaConCopia);
        try
        {
            var r = await enLinea.ConsultarAsync(geometria, precisionMetros, limite.Token);
            var hoy = reloj.Hoy();
            foreach (var c in lector.Cuadros)
                if (guardados.GetValueOrDefault(c)?.Vigente(hoy) != true) cola.Pedir(capa.Id, c);
            return r;
        }
        catch (Exception ex) when (completa && !ct.IsCancellationRequested)
        {
            log.LogWarning("{Capa}: se responde con la copia: {Error}", capa.Id, ex.GetType().Name);
            return DesdeCopia(lector, guardados);
        }
    }

    private ResultadoCapa DesdeCopia(LectorCuadros lector, IReadOnlyDictionary<Cuadro, CuadroGuardado> guardados)
    {
        // Se informa la fecha más antigua de los cuadros usados.
        var dia = lector.Cuadros.Min(c => guardados[c].ObtenidoEl);
        var obtenido = new DateTimeOffset(dia.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-5));
        var hallados = lector.Niveles(guardados, colores).OrderDescending().Select(n => new NivelPeligro(n, niveles[n])).ToList();
        return hallados.Count == 0
            ? ResultadoCapa.SinDato(capa, MotivoSinDato.NoDeterminado, obtenido)
            : ResultadoCapa.ConDato(capa, hallados, obtenido, desactualizado: true);
    }

    // Sin la copia, la consulta en línea sigue siendo útil.
    private async Task<IReadOnlyDictionary<Cuadro, CuadroGuardado>> LeerAsync(IReadOnlyList<Cuadro> cuadros, CancellationToken ct)
    {
        try
        {
            return await copia.LeerAsync(capa.Id, cuadros, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("No se pudo leer la copia del terreno: {Error}", ex.GetType().Name);
            return new Dictionary<Cuadro, CuadroGuardado>();
        }
    }
}

/// <summary>Cuadros por guardar. Si se llena, se descartan: se pedirán en la próxima consulta.</summary>
public sealed class ColaTerreno
{
    private readonly Channel<(string CapaId, Cuadro Cuadro)> _canal = Channel.CreateBounded<(string, Cuadro)>(
        new BoundedChannelOptions(300) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Pedir(string capaId, Cuadro cuadro) => _canal.Writer.TryWrite((capaId, cuadro));

    public IAsyncEnumerable<(string CapaId, Cuadro Cuadro)> LeerAsync(CancellationToken ct) => _canal.Reader.ReadAllAsync(ct);
}

/// <summary>Descarga los cuadros pendientes de uno en uno, para no cargar a INGEMMET.</summary>
public sealed class TrabajadorTerreno(ColaTerreno cola, IMapaTerreno mapa, ILogger<TrabajadorTerreno> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var (capaId, cuadro) in cola.LeerAsync(ct))
        {
            try
            {
                // ImagenAsync guarda la copia.
                await mapa.ImagenAsync(capaId, cuadro, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("No se pudo guardar un cuadro de {Capa}: {Error}", capaId, ex.GetType().Name);
            }
        }
    }
}
