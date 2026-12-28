using System.Text.Json;
using AlertaFen.Domain.Territorio;
using AlertaFen.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.IO.Converters;
using NetTopologySuite.Operation.Union;

namespace AlertaFen.Infrastructure.Territorio;

/// <summary>Aplica las migraciones y crea el límite nacional a partir de los departamentos oficiales.</summary>
public sealed class CargadorLimiteNacional(AlertaFenDbContext db, TimeProvider reloj)
{
    private const int DepartamentosMinimos = 24;

    public async Task<string> EjecutarAsync(string rutaGeoJson, string fuente, CancellationToken ct)
    {
        var json = new JsonSerializerOptions();
        json.Converters.Add(new GeoJsonConverterFactory());

        await using var archivo = File.OpenRead(rutaGeoJson);
        var departamentos = await JsonSerializer.DeserializeAsync<FeatureCollection>(archivo, json, ct)
            ?? throw new InvalidDataException("El archivo no es un FeatureCollection.");
        if (departamentos.Count < DepartamentosMinimos)
            throw new InvalidDataException(
                $"Se esperaban al menos {DepartamentosMinimos} departamentos y hay {departamentos.Count}.");

        var union = UnaryUnionOp.Union(departamentos.Select(d => GeometryFixer.Fix(d.Geometry)).ToList());
        var limite = SinHuecos(union);
        limite.SRID = 4326;

        await db.Database.MigrateAsync(ct);
        var fila = await db.LimiteNacional.SingleOrDefaultAsync(ct);
        if (fila is null)
            db.LimiteNacional.Add(new LimiteNacional { Geometria = limite, Fuente = fuente, CargadoEn = reloj.GetUtcNow() });
        else
            (fila.Geometria, fila.Fuente, fila.CargadoEn) = (limite, fuente, reloj.GetUtcNow());
        await db.SaveChangesAsync(ct);

        return $"Límite nacional cargado: {departamentos.Count} polígonos de origen, {limite.NumPoints} vértices.";
    }

    // Los departamentos no encajan al milímetro: sin esto quedarían huecos falsos dentro del país.
    private static Geometry SinHuecos(Geometry g)
    {
        var poligonos = Enumerable.Range(0, g.NumGeometries).Select(g.GetGeometryN).OfType<Polygon>()
            .Select(p => (Geometry)p.Factory.CreatePolygon(p.Shell)).ToList();
        return UnaryUnionOp.Union(poligonos);
    }
}
