using AlertaFen.Domain.Capas;
using Microsoft.AspNetCore.Mvc;

namespace AlertaFen.Api.Controllers;

[ApiController]
[Route("api/v1/capas")]
public sealed class CapasController : ControllerBase
{
    /// <summary>Capas que la aplicación consulta, con su fuente y escala.</summary>
    [HttpGet]
    public IReadOnlyList<Capa> Listar() => CatalogoCapas.Todas;
}
