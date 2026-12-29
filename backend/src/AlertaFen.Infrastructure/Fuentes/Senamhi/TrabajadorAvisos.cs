using AlertaFen.Application.Avisos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlertaFen.Infrastructure.Fuentes.Senamhi;

/// <summary>Ejecuta la ingesta de avisos en segundo plano dentro de la API.</summary>
public sealed class TrabajadorAvisos(
    IServiceScopeFactory alcances, IOptions<AvisosOpciones> opciones, TimeProvider reloj, ILogger<TrabajadorAvisos> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!opciones.Value.IngestaActiva) return;

        using var temporizador = new PeriodicTimer(TimeSpan.FromMinutes(opciones.Value.MinutosEntreRevisiones), reloj);
        do
        {
            try
            {
                await using var alcance = alcances.CreateAsyncScope();
                await alcance.ServiceProvider.GetRequiredService<IngestaAvisos>().EjecutarAsync(ct);
                await alcance.ServiceProvider.GetRequiredService<IngestaMeteorologicos>().EjecutarAsync(ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la revisión de avisos.");
            }
        } while (await temporizador.WaitForNextTickAsync(ct));
    }
}
