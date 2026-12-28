using NetTopologySuite.Geometries;

namespace AlertaFen.Domain.Avisos;

/// <summary>Copia local del aviso de una capa para un día. Solo vale en su fecha, en hora de Perú.</summary>
public sealed class EmisionAviso
{
    public int Id { get; init; }
    public required string CapaId { get; init; }
    public required DateOnly Fecha { get; init; }
    /// <summary>Última vez que se comprobó con la fuente.</summary>
    public required DateTimeOffset VerificadoEn { get; set; }
    public List<ZonaAviso> Zonas { get; init; } = [];
}

public sealed class ZonaAviso
{
    public int Id { get; init; }
    public int EmisionId { get; init; }
    /// <summary>Número del nivel publicado; 0 si no se reconoce.</summary>
    public required int Nivel { get; init; }
    public required Geometry Geometria { get; init; }
}
