using AlertaFen.Application.Avisos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlertaFen.Infrastructure.Fuentes.Senamhi;

/// <summary>Actualiza los avisos de ríos. Va aparte de los otros avisos, cuya descarga puede tardar varios minutos.</summary>
public sealed class TrabajadorRios(
    RiosSenamhi rios, IConfiguration config, IOptions<AvisosOpciones> opciones, TimeProvider reloj, ILogger<TrabajadorRios> log)
    : BackgroundService
{
    public const string Clave = "Senamhi:ApiKey";

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!opciones.Value.IngestaActiva) return;
        if (string.IsNullOrWhiteSpace(config[Clave]))
        {
            log.LogWarning("Falta Senamhi:ApiKey: no habrá avisos de ríos.");
            return;
        }

        using var temporizador = new PeriodicTimer(TimeSpan.FromMinutes(opciones.Value.MinutosEntreRevisiones), reloj);
        do
        {
            try
            {
                await rios.ActualizarAsync(ct);
                log.LogInformation("Ríos: {Cantidad} avisos vigentes.", rios.Actual!.Avisos.Count);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // El código HTTP distingue clave (401), IP no autorizada (403) y límite de consultas (429).
                log.LogWarning("Falló la lista de avisos de ríos: {Tipo} {Codigo}", ex.GetType().Name, (ex as HttpRequestException)?.StatusCode);
            }
        } while (await temporizador.WaitForNextTickAsync(ct));
    }
}
