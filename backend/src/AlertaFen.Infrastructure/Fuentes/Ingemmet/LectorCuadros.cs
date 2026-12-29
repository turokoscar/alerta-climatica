using AlertaFen.Application.Mapa;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Prepared;
using NetTopologySuite.Geometries.Utilities;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

/// <summary>
/// Obtiene los niveles de un lugar a partir de los colores del mapa.
/// Trabaja en píxeles del nivel de acercamiento 13, donde cada uno mide unos 19 m.
/// </summary>
public sealed class LectorCuadros
{
    public const int Zoom = 13;
    public const int Lado = 256;
    private const double Mundo = (double)Lado * (1 << Zoom);
    private const double MetrosPorPixelEnElEcuador = 40075016.686 / Mundo;
    private const int Tolerancia = 3;

    private static readonly GeometryFactory Fabrica = new();
    private readonly IPreparedGeometry _area;

    /// <summary>Cuadros que toca el lugar.</summary>
    public IReadOnlyList<Cuadro> Cuadros { get; }

    public LectorCuadros(Geometry lugar, double? precisionMetros)
    {
        var latitud = lugar.EnvelopeInternal.Centre.Y;
        var area = new GeometryTransformerPixeles().Transform(lugar);
        if (precisionMetros > 0)
            area = area.Buffer(precisionMetros.Value / (MetrosPorPixelEnElEcuador * Math.Cos(latitud * Math.PI / 180)));
        _area = PreparedGeometryFactory.Prepare(area);

        var e = area.EnvelopeInternal;
        Cuadros = [.. from x in Rango(e.MinX, e.MaxX) from y in Rango(e.MinY, e.MaxY)
                      where Toca(x * Lado, y * Lado, Lado) select new Cuadro(Zoom, x, y)];

        static IEnumerable<int> Rango(double min, double max) =>
            Enumerable.Range((int)(min / Lado), (int)(max / Lado) - (int)(min / Lado) + 1);
    }

    /// <param name="colores">Color de cada nivel en el mapa de INGEMMET.</param>
    public IReadOnlySet<int> Niveles(IReadOnlyDictionary<Cuadro, CuadroGuardado> copia, IReadOnlyDictionary<int, (byte R, byte G, byte B)> colores)
    {
        var niveles = new HashSet<int>();
        foreach (var c in Cuadros)
        {
            var imagen = new ImagenPng(copia[c].Imagen, Lado);
            Recorrer(c.X * Lado, c.Y * Lado, Lado, (x, y) =>
            {
                var p = imagen[x % Lado, y % Lado];
                if (p.A == 0) return;
                foreach (var (nivel, color) in colores)
                    if (Cerca(p.R, color.R) && Cerca(p.G, color.G) && Cerca(p.B, color.B)) niveles.Add(nivel);
            });
        }
        return niveles;

        static bool Cerca(byte a, byte b) => Math.Abs(a - b) <= Tolerancia;
    }

    // Divide en cuatro solo donde pasa el borde: evita comparar píxel por píxel en zonas grandes.
    private void Recorrer(int x, int y, int lado, Action<int, int> visitar)
    {
        var caja = Caja(x, y, lado);
        if (_area.Disjoint(caja)) return;
        if (lado == 1 || _area.Contains(caja))
        {
            for (var i = 0; i < lado; i++)
                for (var j = 0; j < lado; j++) visitar(x + i, y + j);
            return;
        }
        var m = lado / 2;
        Recorrer(x, y, m, visitar);
        Recorrer(x + m, y, m, visitar);
        Recorrer(x, y + m, m, visitar);
        Recorrer(x + m, y + m, m, visitar);
    }

    private bool Toca(int x, int y, int lado) => _area.Intersects(Caja(x, y, lado));

    private static Geometry Caja(int x, int y, int lado) => Fabrica.ToGeometry(new Envelope(x, x + lado, y, y + lado));

    private sealed class GeometryTransformerPixeles : GeometryTransformer
    {
        protected override CoordinateSequence TransformCoordinates(CoordinateSequence coords, Geometry padre) =>
            Fabrica.CoordinateSequenceFactory.Create([.. coords.ToCoordinateArray().Select(c => new Coordinate(
                (c.X + 180) / 360 * Mundo,
                (1 - Math.Asinh(Math.Tan(c.Y * Math.PI / 180)) / Math.PI) / 2 * Mundo))]);
    }
}
