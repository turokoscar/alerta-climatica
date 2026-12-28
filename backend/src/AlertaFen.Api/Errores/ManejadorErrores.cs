using AlertaFen.Application.Errores;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AlertaFen.Api.Errores;

/// <summary>Convierte los errores conocidos a Problem Details. Los demás siguen al manejador por defecto (500).</summary>
public sealed class ManejadorErrores(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var problema = ex switch
        {
            SolicitudInvalidaException s => new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = "No se puede consultar este lugar",
                Detail = s.Message,
                Extensions = { ["codigo"] = s.Codigo }
            },
            ServicioNoListoException s => new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "El servicio aún no está listo",
                Detail = s.Message,
                Extensions = { ["codigo"] = "servicio_no_listo" }
            },
            FuenteNoDisponibleException f => new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Una fuente no responde",
                Detail = f.Message,
                Extensions = { ["codigo"] = "fuente_no_disponible" }
            },
            _ => null
        };
        if (problema is null) return false;

        http.Response.StatusCode = problema.Status!.Value;
        return await problemas.TryWriteAsync(new() { HttpContext = http, ProblemDetails = problema, Exception = ex });
    }
}
