using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Abstracciones;

public sealed record EvaluacionTerritorio(bool DentroDelPeru, double AreaKm2);

/// <param name="Otros">La zona toca más distritos; se nombra el que ocupa más superficie.</param>
public sealed record Lugar(string Distrito, string Provincia, string Departamento, bool Otros);

public sealed record DistritoEnLista(string Ubigeo, string Nombre, string Provincia, string Departamento);

/// <param name="Geometria">Siempre MultiPolygon: algunos distritos tienen partes separadas.</param>
public sealed record DistritoConLimite(string Nombre, string Provincia, string Departamento, Geometry Geometria);

public interface ITerritorioRepositorio
{
    /// <summary>Devuelve null si el límite nacional todavía no se ha cargado.</summary>
    Task<EvaluacionTerritorio?> EvaluarAsync(Geometry geometria, CancellationToken ct);

    /// <summary>Devuelve null si ningún distrito cubre el lugar.</summary>
    Task<Lugar?> UbicarAsync(Geometry geometria, CancellationToken ct);

    Task<IReadOnlyList<DistritoEnLista>> ListarDistritosAsync(CancellationToken ct);

    /// <summary>Distrito con su límite simplificado; null si el ubigeo no existe.</summary>
    Task<DistritoConLimite?> DistritoAsync(string ubigeo, CancellationToken ct);
}
