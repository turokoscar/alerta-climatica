using System.Text.Json;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

/// <summary>Traduce la geometría consultada al formato de ArcGIS REST.</summary>
public static class GeometriaArcGis
{
    private const double MetrosPorGrado = 111_320;
    private const int LadosCirculo = 24;

    public static (string Json, string Tipo) Convertir(Geometry geometria, double? radioMetros) => geometria switch
    {
        // Con GPS impreciso se consulta todo el círculo de error, para no ocultar un nivel vecino.
        Point p when radioMetros > 0 => (Poligono(Circulo(p, radioMetros.Value)), "esriGeometryPolygon"),
        Point p => (Serializar(new { x = p.X, y = p.Y, spatialReference = Wgs84 }), "esriGeometryPoint"),
        Polygon or MultiPolygon => (Poligono(geometria), "esriGeometryPolygon"),
        _ => throw new NotSupportedException($"Geometría no admitida: {geometria.GeometryType}")
    };

    /// <summary>Distancia en metros entre un punto y la geometría; 0 si está dentro. Válida para distancias cortas.</summary>
    public static double DistanciaMetros(Geometry geometria, double lon, double lat)
    {
        var escala = AffineTransformation.ScaleInstance(MetrosPorGrado * Math.Cos(lat * Math.PI / 180), MetrosPorGrado);
        return escala.Transform(geometria).Distance(escala.Transform(new Point(lon, lat)));
    }

    private static readonly object Wgs84 = new { wkid = 4326 };

    private static string Serializar(object o) => JsonSerializer.Serialize(o);

    private static string Poligono(Geometry geometria)
    {
        // Normalize deja el anillo exterior en sentido horario y los huecos al revés, como exige ArcGIS.
        // ArcGIS recibe las partes separadas como más anillos del mismo polígono.
        var copia = geometria.Copy();
        copia.Normalize();
        var anillos = Enumerable.Range(0, copia.NumGeometries).Select(i => (Polygon)copia.GetGeometryN(i))
            .SelectMany(p => new[] { p.Shell }.Concat(p.Holes))
            .Select(a => a.Coordinates.Select(c => new[] { c.X, c.Y }));
        return Serializar(new { rings = anillos, spatialReference = Wgs84 });
    }

    private static Polygon Circulo(Point centro, double radio)
    {
        // Polígono circunscrito: contiene el círculo completo.
        var r = radio / Math.Cos(Math.PI / LadosCirculo) / MetrosPorGrado;
        var rLon = r / Math.Cos(centro.Y * Math.PI / 180);
        var puntos = Enumerable.Range(0, LadosCirculo + 1)
            .Select(i => 2 * Math.PI * (i % LadosCirculo) / LadosCirculo)
            .Select(a => new Coordinate(centro.X + rLon * Math.Cos(a), centro.Y + r * Math.Sin(a)));
        return centro.Factory.CreatePolygon([.. puntos]);
    }
}
