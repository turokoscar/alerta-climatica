using AlertaFen.Application.Consultas;
using AlertaFen.Application.Salud;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AlertaFen.Api.Controllers;

[ApiController]
[Route("api/v1/salud")]
public sealed class SaludController(ISaludServicio servicio) : ControllerBase
{
    /// <summary>Casos de dengue y leptospirosis reportados en el distrito.</summary>
    [HttpPost]
    [EnableRateLimiting(Limites.Consultas)]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<SaludRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<SaludRespuesta> Consultar(ConsultaPeticion peticion, CancellationToken ct) =>
        servicio.ConsultarAsync(peticion, ct);
}
