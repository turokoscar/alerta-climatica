namespace AlertaFen.Domain.Terreno;

/// <summary>Copia de un cuadro del mapa de INGEMMET. No guarda puntos ni zonas consultadas por las personas.</summary>
public sealed class CuadroTerreno
{
    public required string CapaId { get; init; }
    public int Z { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public required byte[] Imagen { get; set; }
    /// <summary>Solo el día, en hora de Perú: la hora permitiría deducir cuándo se consultó un lugar.</summary>
    public DateOnly ObtenidoEl { get; set; }
}
