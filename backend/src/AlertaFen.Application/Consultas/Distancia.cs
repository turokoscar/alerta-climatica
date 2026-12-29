using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;

namespace AlertaFen.Application.Consultas;

public static class Distancia
{
    private const double MetrosPorGrado = 111_320;

    /// <summary>Distancia en metros, en línea recta, entre un punto y la geometría; 0 si está dentro. Válida para distancias cortas.</summary>
    public static double Metros(Geometry geometria, double lon, double lat)
    {
        var escala = AffineTransformation.ScaleInstance(MetrosPorGrado * Math.Cos(lat * Math.PI / 180), MetrosPorGrado);
        return escala.Transform(geometria).Distance(escala.Transform(new Point(lon, lat)));
    }
}
