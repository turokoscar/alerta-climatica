using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Consultas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NetTopologySuite.Geometries;

namespace AlertaFen.Api.Controllers;

public sealed record LimitePeticion(string? Ubigeo);

public sealed record LimiteRespuesta(string Ubigeo, Geometry Geometria);

[ApiController]
[Route("api/v1/distritos")]
public sealed class DistritosController(ITerritorioRepositorio territorio, ValidadorLugar validador) : ControllerBase
{
    /// <summary>Distritos del Perú con su ubigeo.</summary>
    [HttpGet]
    [ResponseCache(Duration = 24 * 60 * 60)]
    public Task<IReadOnlyList<DistritoEnLista>> Listar(CancellationToken ct) => territorio.ListarDistritosAsync(ct);

    /// <summary>Límite simplificado de un distrito. Va por POST para que el lugar elegido no quede en los registros.</summary>
    [HttpPost("limite")]
    [EnableRateLimiting(Limites.Consultas)]
    [ProducesResponseType<LimiteRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<LimiteRespuesta> Limite(LimitePeticion peticion, CancellationToken ct) =>
        new(peticion.Ubigeo!, (await validador.DistritoAsync(peticion.Ubigeo, ct)).Geometria);
}
