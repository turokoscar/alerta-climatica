using AlertaFen.Application.Consultas;
using AlertaFen.Application.Rios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AlertaFen.Api.Controllers;

[ApiController]
[Route("api/v1/rios")]
public sealed class RiosController(IRiosServicio servicio) : ControllerBase
{
    /// <summary>Avisos de crecida de ríos cerca de un lugar.</summary>
    [HttpPost]
    [EnableRateLimiting(Limites.Consultas)]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<RiosRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<RiosRespuesta> Consultar(ConsultaPeticion peticion, CancellationToken ct) =>
        servicio.ConsultarAsync(peticion, ct);
}
