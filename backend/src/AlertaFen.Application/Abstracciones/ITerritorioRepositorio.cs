using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Abstracciones;

public sealed record EvaluacionTerritorio(bool DentroDelPeru, double AreaKm2);

/// <param name="Otros">La zona toca más distritos; se nombra el que ocupa más superficie.</param>
public sealed record Lugar(string Distrito, string Provincia, string Departamento, bool Otros);

public interface ITerritorioRepositorio
{
    /// <summary>Devuelve null si el límite nacional todavía no se ha cargado.</summary>
    Task<EvaluacionTerritorio?> EvaluarAsync(Geometry geometria, CancellationToken ct);

    /// <summary>Devuelve null si ningún distrito cubre el lugar.</summary>
    Task<Lugar?> UbicarAsync(Geometry geometria, CancellationToken ct);
}
