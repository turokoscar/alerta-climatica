using AlertaFen.Application.Consultas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AlertaFen.Api.Controllers;

[ApiController]
[Route("api/v1/consultas")]
public sealed class ConsultasController(IConsultaServicio servicio) : ControllerBase
{
    /// <summary>Avisos de hoy y peligro del terreno en un punto o polígono dentro del Perú.</summary>
    [HttpPost]
    [EnableRateLimiting(Limites.Consultas)]
    [RequestSizeLimit(64 * 1024)]
    [ProducesResponseType<ConsultaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public Task<ConsultaRespuesta> Consultar(ConsultaPeticion peticion, CancellationToken ct) =>
        servicio.ConsultarAsync(peticion, ct);
}
