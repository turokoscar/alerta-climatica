using System.Globalization;
using System.Net.Http.Json;
using AlertaFen.Application.Vias;
using Microsoft.Extensions.Logging;

namespace AlertaFen.Infrastructure.Fuentes.Provias;

/// <summary>
/// Emergencias activas del visor público de Provías Nacional. Se registra una sola vez, por su copia en memoria.
/// Su servicio de mapas no se usa: el 29/12/2026 llevaba desde septiembre sin actualizarse.
/// </summary>
public sealed class FuenteProvias(IHttpClientFactory clientes, TimeProvider reloj, ILogger<FuenteProvias> log) : IFuenteVias, IDisposable
{
    public const string Cliente = "provias";

    // Sin los tipos de administración, el servicio responde con éxito y sin datos.
    private const string Ruta = "EmergenciaVial/PanelGetEmergenciaList" +
        "?fecha=&idDepartamento=&idZonal=&searchValue=&histo=false&idTipoAdministracion=1_2_3_4_5_6_7";

    private static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan EsperaTrasFalla = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan EdadMaxima = TimeSpan.FromHours(24);

    /// <summary>Obras preventivas: figuran en la misma lista, pero no son un daño.</summary>
    private static readonly string[] Prevencion =
        ["OTROS TRABAJOS DE PREV", "PROTECCI", "ENCAUSAMIENTO", "ENCAUZAMIENTO", "CORRECCI", "ACONDICIONAMIENTO", "REPARACI"];

    private readonly SemaphoreSlim _turno = new(1);
    private EmergenciasViales? _copia;
    private DateTimeOffset _proximoIntento;

    public async Task<EmergenciasViales> ObtenerAsync(CancellationToken ct)
    {
        if (Fresca() is { } fresca) return fresca;
        // Una sola descarga a la vez: los demás esperan su resultado.
        await _turno.WaitAsync(ct);
        try
        {
            if (Fresca() is { } otra) return otra;
            var ahora = reloj.GetUtcNow();
            if (ahora < _proximoIntento) return Antigua(ahora) ?? throw new HttpRequestException("La fuente falló hace poco.");
            try
            {
                return _copia = new(await DescargarAsync(ct), ahora, false);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _proximoIntento = ahora + EsperaTrasFalla;
                if (Antigua(ahora) is not { } antigua) throw;
                log.LogWarning("Emergencias viales: se responde con la copia: {Error}", ex.GetType().Name);
                return antigua;
            }
        }
        finally
        {
            _turno.Release();
        }
    }

    public void Dispose() => _turno.Dispose();

    private EmergenciasViales? Fresca() => _copia is { } c && reloj.GetUtcNow() - c.ObtenidoEn < Vigencia ? c : null;

    private EmergenciasViales? Antigua(DateTimeOffset ahora) =>
        _copia is { } c && ahora - c.ObtenidoEn < EdadMaxima ? c with { Desactualizado = true } : null;

    private async Task<IReadOnlyList<EmergenciaVial>> DescargarAsync(CancellationToken ct)
    {
        var r = await clientes.CreateClient(Cliente).GetFromJsonAsync<Respuesta>(Ruta, ct);
        // En el país siempre hay emergencias activas: una lista vacía es una falla, no una buena noticia.
        if (r is not { Success: true, Data.Count: > 0 }) throw new InvalidDataException("Lista vacía o con error.");

        return [.. r.Data
            .Where(e => e.CodigoCondicionTransito != "01") // Paso normal.
            .Where(e => e.CodigoCondicionTransito == "03" || !Prevencion.Any(p => e.TipoEmergencia?.TrimStart().StartsWith(p, StringComparison.OrdinalIgnoreCase) == true))
            .Where(e => e is { Latitud: not 0, Longitud: not 0 })
            .Select(e => new EmergenciaVial(Math.Round(e.Latitud, 5), Math.Round(e.Longitud, 5),
                e.CodigoCondicionTransito switch { "02" => Paso.Restringido, "03" => Paso.Interrumpido, _ => Paso.PorConfirmar },
                Texto(e.TipoEmergencia) ?? "Emergencia vial", Texto(e.Ruta) ?? "sin código", Texto(e.Sector),
                DateOnly.TryParseExact(e.Fecha, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : null))];
    }

    private static string? Texto(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private sealed record Respuesta(bool Success, List<Elemento>? Data);

    private sealed record Elemento(
        string? CodigoCondicionTransito, double Latitud, double Longitud, string? Ruta, string? Sector, string? TipoEmergencia, string? Fecha);
}
