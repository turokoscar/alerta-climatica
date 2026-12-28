using NetTopologySuite.Geometries;

namespace AlertaFen.Domain.Territorio;

/// <summary>Distrito con su límite (EPSG:4326). El identificador es el código de seis cifras de la fuente.</summary>
public sealed class Distrito
{
    public required string Id { get; init; }
    public required string Nombre { get; init; }
    public required string Provincia { get; init; }
    public required string Departamento { get; init; }
    public required Geometry Geometria { get; init; }
}
