using AlertaFen.Application.Avisos;
using AlertaFen.Application.Salud;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlertaFen.Infrastructure.Fuentes.Cdc;

/// <summary>Lee la sala diaria una vez al día. Si falla, conserva el último reporte y reintenta cada dos horas.</summary>
public sealed class TrabajadorSalud(
    SalaDiaria sala, IReportesSalud reportes, IOptions<AvisosOpciones> opciones, TimeProvider reloj, ILogger<TrabajadorSalud> log)
    : BackgroundService
{
    private static readonly TimeSpan Revision = TimeSpan.FromHours(2), EntreLecturas = TimeSpan.FromHours(22);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!opciones.Value.IngestaActiva) return;
        using var temporizador = new PeriodicTimer(Revision, reloj);
        do
        {
            try
            {
                var ultimo = (await reportes.LeerAsync(ct)).Min(r => (DateTimeOffset?)r.ObtenidoEn);
                if (reloj.GetUtcNow() - ultimo < EntreLecturas) continue;
                var nuevos = await sala.LeerAsync(ct);
                await reportes.GuardarAsync(nuevos, ct);
                log.LogInformation("Salud: reporte con corte al {Corte} guardado.", nuevos[0].Corte);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("Falló la lectura de la sala diaria de salud: {Tipo}: {Mensaje}", ex.GetType().Name, ex.Message);
            }
        } while (await temporizador.WaitForNextTickAsync(ct));
    }
}
