using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlertaFen.Application.Avisos;

/// <summary>Busca avisos meteorológicos nuevos probando los números siguientes y guarda los de lluvia, día por día.</summary>
public sealed class IngestaMeteorologicos(
    IDescargaMeteorologicos fuente, IMeteorologicosRepositorio repositorio,
    IOptions<AvisosOpciones> opciones, TimeProvider reloj, ILogger<IngestaMeteorologicos> log)
{
    // El más antiguo que seguía vigente cuando se empezó a usar este servicio, el 29/12/2026.
    private const int AnioInicial = 2026, NumeroInicial = 535;
    /// <summary>Números que se prueban más allá del último, por si SENAMHI se salta uno.</summary>
    private const int Adelanto = 2;
    /// <summary>Números que se vuelven a probar por si se publicaron en desorden.</summary>
    private const int Atraso = 5;
    private const int MaximoPorRevision = 20;
    private const int MaximoDias = 10;

    public async Task EjecutarAsync(CancellationToken ct)
    {
        var hoy = reloj.Hoy();
        var (nuevos, completa) = (0, true);
        // En los primeros días de enero aún puede salir algún aviso con la numeración anterior.
        foreach (var anio in new[] { hoy.AddDays(-3).Year, hoy.Year }.Distinct())
        {
            var (n, c) = await BuscarAsync(anio, hoy, ct);
            nuevos += n;
            completa &= c;
        }
        await ReconfirmarAsync(hoy, todos: nuevos > 0, ct);
        await repositorio.EliminarAnterioresAsync(hoy, ct);
        if (completa) await repositorio.MarcarRevisionAsync(reloj.GetUtcNow(), ct);
    }

    private async Task<(int Nuevos, bool Completa)> BuscarAsync(int anio, DateOnly hoy, CancellationToken ct)
    {
        var conocidos = await repositorio.ConocidosAsync(anio, ct);
        var inicio = anio == AnioInicial ? NumeroInicial : 1;
        var ultimo = conocidos.Count > 0 ? conocidos.Max() : inicio - 1;
        var (nuevos, pedidos, completa) = (0, 0, true);

        for (var numero = Math.Max(inicio, ultimo - Atraso); numero <= ultimo + Adelanto; numero++)
        {
            if (conocidos.Contains(numero)) continue;
            if (++pedidos > MaximoPorRevision) return (nuevos, false);
            try
            {
                if (!await RevisarAsync(anio, numero, hoy, ct)) continue;
                nuevos++;
                ultimo = Math.Max(ultimo, numero);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // No se registra: se reintenta completo en la próxima revisión.
                completa = false;
                log.LogWarning("No se pudo leer el aviso meteorológico {Numero}-{Anio}: {Tipo}", numero, anio, ex.GetType().Name);
            }
        }
        return (nuevos, completa);
    }

    private async Task<bool> RevisarAsync(int anio, int numero, DateOnly hoy, CancellationToken ct)
    {
        var clave = new ClaveMeteo(anio, numero, 1);
        if (await fuente.LeerAsync(clave, ct) is not { } dia) return false;

        var esLluvia = dia.EsLluvia;
        var guardados = 0;
        for (var d = esLluvia ? dia : null; d is not null && clave.Mapa <= MaximoDias; d = await fuente.LeerAsync(clave, ct))
        {
            if (d.Fecha >= hoy && !d.Reemplazado)
            {
                await repositorio.GuardarDiaAsync(clave, d.Fecha, await fuente.DescargarAsync(clave, ct), reloj.GetUtcNow(), ct);
                guardados++;
            }
            clave = clave with { Mapa = clave.Mapa + 1 };
        }
        await repositorio.RegistrarAsync(anio, numero, esLluvia, ct);
        log.LogInformation("Aviso meteorológico {Numero}-{Anio}: {Detalle}.", numero, anio,
            esLluvia ? $"lluvia, {guardados} días guardados" : "no es de lluvia");
        return true;
    }

    /// <summary>Retira los días que un aviso posterior reemplazó.</summary>
    private async Task ReconfirmarAsync(DateOnly hoy, bool todos, CancellationToken ct)
    {
        var plazo = TimeSpan.FromHours(opciones.Value.HorasEntreDescargas);
        foreach (var dia in await repositorio.DiasAsync(hoy, ct))
        {
            if (!todos && reloj.GetUtcNow() - dia.VerificadoEn < plazo) continue;
            try
            {
                // Si deja de responder no se retira: el aviso sigue siendo el último conocido.
                if (await fuente.LeerAsync(dia.Clave, ct) is not { } actual) continue;
                if (actual.Reemplazado) await repositorio.EliminarDiaAsync(dia.Clave, ct);
                else await repositorio.ConfirmarDiaAsync(dia.Clave, reloj.GetUtcNow(), ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("No se pudo confirmar {Aviso}: {Tipo}", dia.Clave, ex.GetType().Name);
            }
        }
    }
}
