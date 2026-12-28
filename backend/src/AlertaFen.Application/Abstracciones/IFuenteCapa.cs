using AlertaFen.Domain.Capas;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Abstracciones;

/// <summary>Adaptador de una capa. Cada fuente se implementa en Infrastructure y se registra por separado.</summary>
public interface IFuenteCapa
{
    string CapaId { get; }

    Task<ResultadoCapa> ConsultarAsync(Geometry geometria, double? precisionMetros, CancellationToken ct);
}
