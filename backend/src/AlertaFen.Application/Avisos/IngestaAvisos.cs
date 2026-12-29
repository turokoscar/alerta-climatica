using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlertaFen.Application.Avisos;

public sealed class AvisosOpciones
{
    public const string Seccion = "Avisos";

    public bool IngestaActiva { get; set; } = true;
    /// <summary>Cada cuánto se revisa si falta algo.</summary>
    public int MinutosEntreRevisiones { get; set; } = 15;
    /// <summary>Con el aviso vigente ya guardado, cada cuánto se vuelve a descargar.</summary>
    public double HorasEntreDescargas { get; set; } = 3;
    /// <summary>Pasado este tiempo sin comprobarla, la copia se marca como desactualizada.</summary>
    public double HorasMaximasSinVerificar { get; set; } = 7;
}

/// <summary>Mantiene la copia local de los avisos con el menor número de descargas posible.</summary>
public sealed class IngestaAvisos(
    IEnumerable<IDescargaAvisos> descargas, IAvisosRepositorio repositorio,
    IOptions<AvisosOpciones> opciones, TimeProvider reloj, ILogger<IngestaAvisos> log)
{
    public async Task EjecutarAsync(CancellationToken ct)
    {
        foreach (var descarga in descargas)
        {
            try
            {
                await ActualizarAsync(descarga, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Se conserva la copia anterior y se reintenta en la próxima revisión.
                log.LogWarning("No se pudo actualizar {Capa}: {Tipo}: {Error}", descarga.CapaId, ex.GetType().Name, ex.Message);
            }
        }
    }

    private async Task ActualizarAsync(IDescargaAvisos descarga, CancellationToken ct)
    {
        var fechas = reloj.FechasUtiles(descarga.CapaId);
        DateOnly? guardada = null;
        DateTimeOffset? verificado = null;
        foreach (var fecha in fechas)
        {
            verificado = await repositorio.VerificadoEnAsync(descarga.CapaId, fecha, ct);
            if (verificado is null) continue;
            guardada = fecha;
            break;
        }
        if (guardada == fechas[0] && Reciente(verificado)) return;

        // Que la fuente vuelva a un aviso anterior al guardado no confirma nada.
        var publicada = await descarga.FechaPublicadaAsync(ct);
        if (!(publicada >= (guardada ?? fechas[^1])))
        {
            log.LogInformation("{Capa}: la fuente no publica un aviso utilizable.", descarga.CapaId);
            return;
        }
        if (publicada == guardada && Reciente(verificado)) return;

        var zonas = await descarga.DescargarAsync(ct);
        await repositorio.GuardarAsync(descarga.CapaId, zonas, fechas[^1], reloj.GetUtcNow(), ct);
        log.LogInformation("{Capa}: {Total} zonas guardadas del aviso del {Fecha}.", descarga.CapaId, zonas.Count, publicada);
    }

    private bool Reciente(DateTimeOffset? verificado) =>
        reloj.GetUtcNow() - verificado < TimeSpan.FromHours(opciones.Value.HorasEntreDescargas);
}
