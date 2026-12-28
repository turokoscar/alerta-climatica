using NetTopologySuite.Geometries;

namespace AlertaFen.Domain.Territorio;

/// <summary>Límite del Perú (EPSG:4326). Hay una sola fila.</summary>
public sealed class LimiteNacional
{
    public const int IdUnico = 1;

    public int Id { get; init; } = IdUnico;
    public required Geometry Geometria { get; set; }
    public required string Fuente { get; set; }
    public DateTimeOffset CargadoEn { get; set; }
}
