using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Abstracciones;

public sealed record EvaluacionTerritorio(bool DentroDelPeru, double AreaKm2);

public interface ITerritorioRepositorio
{
    /// <summary>Devuelve null si el límite nacional todavía no se ha cargado.</summary>
    Task<EvaluacionTerritorio?> EvaluarAsync(Geometry geometria, CancellationToken ct);
}
