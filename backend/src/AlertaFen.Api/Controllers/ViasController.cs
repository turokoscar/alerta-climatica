using AlertaFen.Application.Consultas;
using AlertaFen.Application.Vias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AlertaFen.Api.Controllers;

[ApiController]
[Route("api/v1/vias")]
public sealed class ViasController(IViasServicio servicio) : ControllerBase
{
    /// <summary>Daños en carreteras nacionales cerca del lugar. Va aparte para no demorar los avisos.</summary>
    [HttpPost]
    [EnableRateLimiting(Limites.Clima)]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<ViasRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<ViasRespuesta> Cercanas(ConsultaPeticion peticion, CancellationToken ct) => servicio.CercanasAsync(peticion, ct);

    /// <summary>Todas las del país, para pintarlas en el mapa.</summary>
    [HttpGet]
    [EnableRateLimiting(Limites.Mapa)]
    public async Task<EmergenciasViales> Todas(CancellationToken ct)
    {
        var todas = await servicio.TodasAsync(ct);
        Response.Headers.CacheControl = "public, max-age=300";
        return todas;
    }
}
