using AlertaFen.Application.Clima;
using AlertaFen.Application.Consultas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AlertaFen.Api.Controllers;

[ApiController]
[Route("api/v1/clima")]
public sealed class ClimaController(IClimaServicio servicio) : ControllerBase
{
    /// <summary>Pronóstico aproximado de hoy. Va aparte para no demorar los avisos.</summary>
    [HttpPost]
    [EnableRateLimiting(Limites.Clima)]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<ClimaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<ClimaRespuesta> Consultar(ConsultaPeticion peticion, CancellationToken ct) =>
        servicio.ConsultarAsync(peticion, ct);
}
