namespace AlertaFen.Application.Rios;

public sealed record Sitio(string Nombre, double Latitud, double Longitud);

/// <summary>Aviso hidrológico de crecida. SENAMHI lo emite por estación y no dibuja la zona que se inundaría.</summary>
/// <param name="Nivel">2 moderado, 3 fuerte, 4 extremo.</param>
/// <param name="MedidoEn">Medición que motivó el aviso; puede tener varios días. Null si no se pudo leer el detalle.</param>
/// <param name="Poblados">Centros poblados que SENAMHI considera que podrían afectarse.</param>
public sealed record AvisoRio(
    int Id, string Rio, int Nivel, DateTimeOffset Inicio, DateTimeOffset Fin, DateTimeOffset? MedidoEn,
    Sitio Estacion, IReadOnlyList<Sitio> Poblados);

public sealed record CopiaRios(DateTimeOffset ObtenidoEn, IReadOnlyList<AvisoRio> Avisos);

public interface ICopiaRios
{
    /// <summary>Última lista obtenida; null si aún no se obtuvo ninguna.</summary>
    CopiaRios? Actual { get; }
}
