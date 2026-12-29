using AlertaFen.Application.Mapa;
using AlertaFen.Domain.Capas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AlertaFen.Api.Controllers;

/// <summary>Capas para pintar sobre el mapa.</summary>
[ApiController]
[Route("api/v1/mapa")]
[EnableRateLimiting(Limites.Mapa)]
public sealed class MapaController(IMapaServicio servicio) : ControllerBase
{
    [HttpGet("avisos/{capaId}/{z:int}/{x:int}/{y:int}")]
    public async Task<ActionResult<IReadOnlyList<FormaAviso>>> Aviso(string capaId, int z, int x, int y, CancellationToken ct)
    {
        var cuadro = new Cuadro(z, x, y);
        if (!cuadro.TocaPeru(4, 12) || !CatalogoCapas.Todas.Any(c => c.Id == capaId && c.Tipo == TipoCapa.Aviso)) return NotFound();
        var formas = await servicio.AvisoAsync(capaId, cuadro, ct);
        Guardable(TimeSpan.FromMinutes(10));
        return Ok(formas);
    }

    [HttpGet("terreno/{capaId}/{z:int}/{x:int}/{y:int}.png")]
    public async Task<IActionResult> Terreno(string capaId, int z, int x, int y, CancellationToken ct)
    {
        // Más lejos que el nivel 10, INGEMMET tarda hasta 20 segundos por imagen (medido el 28/12/2026).
        // Más cerca que el 13 basta con ampliar: así el mapa y la consulta comparten la misma copia.
        var cuadro = new Cuadro(z, x, y);
        if (!cuadro.TocaPeru(10, 13) || await servicio.TerrenoAsync(capaId, cuadro, ct) is not { } imagen) return NotFound();
        Guardable(TimeSpan.FromDays(7));
        return File(imagen, "image/png");
    }

    [HttpGet("lugares-criticos")]
    public async Task<IReadOnlyList<LugarCritico>> LugaresCriticos(CancellationToken ct)
    {
        var lugares = await servicio.LugaresCriticosAsync(ct);
        Guardable(TimeSpan.FromHours(12));
        return lugares;
    }

    private void Guardable(TimeSpan duracion) => Response.Headers.CacheControl = $"public, max-age={(int)duracion.TotalSeconds}";
}
