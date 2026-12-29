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
        var vigentes = reloj.FechasVigentes(descarga.CapaId);
        var (hoy, desde) = (vigentes[0], vigentes[^1]);
        var verificado = await repositorio.VerificadoEnAsync(descarga.CapaId, hoy, ct);
        if (Reciente(verificado)) return;

        // Con el de hoy ya guardado, que la fuente vuelva al de ayer no confirma nada.
        var publicada = await descarga.FechaPublicadaAsync(ct);
        if (!(publicada >= (verificado is null ? desde : hoy)))
        {
            log.LogInformation("{Capa}: la fuente aún no publica un aviso vigente.", descarga.CapaId);
            return;
        }
        // Todavía rige el de ayer y ya está guardado.
        if (publicada < hoy && Reciente(await repositorio.VerificadoEnAsync(descarga.CapaId, desde, ct))) return;

        var zonas = await descarga.DescargarAsync(ct);
        await repositorio.GuardarAsync(descarga.CapaId, zonas, desde, reloj.GetUtcNow(), ct);
        log.LogInformation("{Capa}: {Total} zonas guardadas.", descarga.CapaId, zonas.Count);
    }

    private bool Reciente(DateTimeOffset? verificado) =>
        reloj.GetUtcNow() - verificado < TimeSpan.FromHours(opciones.Value.HorasEntreDescargas);
}
