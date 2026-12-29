namespace AlertaFen.Application.Mapa;

/// <summary>Cuadro del mapa en la numeración habitual de la web (EPSG:3857).</summary>
public readonly record struct Cuadro(int Z, int X, int Y)
{
    // Rectángulo que contiene al Perú.
    private const double Oeste = -81.5, Este = -68.5, Sur = -18.5, Norte = 0.1;

    /// <summary>Fuera del Perú no se atiende: evita que se use la API para descargar otros mapas.</summary>
    public bool TocaPeru(int zoomMinimo, int zoomMaximo)
    {
        if (Z < zoomMinimo || Z > zoomMaximo) return false;
        return X >= Columna(Oeste) && X <= Columna(Este) && Y >= Fila(Norte) && Y <= Fila(Sur);
    }

    private int Columna(double lon) => (int)Math.Floor((lon + 180) / 360 * (1 << Z));

    private int Fila(double lat) =>
        (int)Math.Floor((1 - Math.Asinh(Math.Tan(lat * Math.PI / 180)) / Math.PI) / 2 * (1 << Z));
}

/// <param name="Trazo">Contorno en formato SVG, dentro de un cuadro de 1024 × 1024.</param>
public sealed record FormaAviso(int Nivel, string Trazo);

public sealed record LugarCritico(double Lat, double Lon, string Nombre, string Peligro, string? Distrito);

public interface IMapaAvisos
{
    /// <summary>Devuelve null si no hay copia del aviso de ese día; una lista vacía significa que nada cruza el cuadro.</summary>
    Task<IReadOnlyList<FormaAviso>?> ObtenerAsync(string capaId, DateOnly fecha, Cuadro cuadro, CancellationToken ct);

    /// <summary>Avisos meteorológicos de lluvia de un día. Null si no hay ninguno guardado para esa fecha.</summary>
    Task<IReadOnlyList<FormaAviso>?> MeteorologicosAsync(DateOnly fecha, Cuadro cuadro, CancellationToken ct);
}

public interface IMapaTerreno
{
    /// <summary>Imagen PNG con los colores oficiales. Devuelve null si la capa no tiene imagen.</summary>
    Task<byte[]?> ImagenAsync(string capaId, Cuadro cuadro, CancellationToken ct);

    Task<IReadOnlyList<LugarCritico>> LugaresCriticosAsync(CancellationToken ct);
}
