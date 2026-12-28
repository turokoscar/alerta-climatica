using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AlertaFen.Domain.Territorio;
using AlertaFen.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.IO.Converters;

namespace AlertaFen.Infrastructure.Territorio;

/// <summary>Reemplaza los distritos por los del archivo oficial. Requiere las tablas ya creadas.</summary>
public sealed partial class CargadorDistritos(AlertaFenDbContext db)
{
    private const int DistritosMinimos = 1800;

    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-PE");

    private static readonly HashSet<string> Enlaces = ["de", "del", "la", "las", "los", "el", "y"];

    /// <summary>La fuente no trae tildes. Solo se corrigen palabras que no admiten duda.</summary>
    private static readonly Dictionary<string, string> Tildes = new()
    {
        ["ancash"] = "áncash", ["apurimac"] = "apurímac", ["huanuco"] = "huánuco", ["junin"] = "junín",
        ["martin"] = "martín", ["peru"] = "perú", ["rio"] = "río", ["jose"] = "josé", ["maria"] = "maría",
        ["jesus"] = "jesús", ["andres"] = "andrés", ["tomas"] = "tomás", ["sebastian"] = "sebastián",
        ["agustin"] = "agustín", ["joaquin"] = "joaquín", ["ramon"] = "ramón", ["concepcion"] = "concepción",
        ["asuncion"] = "asunción", ["contumaza"] = "contumazá", ["rimac"] = "rímac",
        ["roman"] = "román", ["calleria"] = "callería", ["nicolas"] = "nicolás", ["simon"] = "simón"
    };

    public async Task<string> EjecutarAsync(string rutaGeoJson, CancellationToken ct)
    {
        var json = new JsonSerializerOptions();
        json.Converters.Add(new GeoJsonConverterFactory());

        await using var archivo = File.OpenRead(rutaGeoJson);
        var origen = await JsonSerializer.DeserializeAsync<FeatureCollection>(archivo, json, ct)
            ?? throw new InvalidDataException("El archivo no es un FeatureCollection.");
        if (origen.Count < DistritosMinimos)
            throw new InvalidDataException($"Se esperaban al menos {DistritosMinimos} distritos y hay {origen.Count}.");

        var distritos = origen.Select(f =>
        {
            var geometria = GeometryFixer.Fix(f.Geometry);
            geometria.SRID = 4326;
            return new Distrito
            {
                Id = Texto(f, "iddist"),
                Nombre = NombrePropio(Texto(f, "nombdist")),
                Provincia = NombrePropio(Texto(f, "nombprov")),
                Departamento = NombrePropio(Texto(f, "nombdep")),
                Geometria = geometria
            };
        }).ToList();

        // Todo o nada: mientras tanto, la versión anterior sigue atendiendo.
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await db.Distritos.ExecuteDeleteAsync(ct);
        db.Distritos.AddRange(distritos);
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return $"Distritos cargados: {distritos.Count}.";
    }

    /// <summary>"SAN JUAN DE LURIGANCHO" pasa a "San Juan de Lurigancho".</summary>
    public static string NombrePropio(string mayusculas) =>
        Palabra().Replace(mayusculas.Trim().Replace('_', ' ').ToLower(Espanol), m =>
        {
            if (m.Index > 0 && Enlaces.Contains(m.Value)) return m.Value;
            var palabra = Tildes.GetValueOrDefault(m.Value, m.Value);
            return char.ToUpper(palabra[0], Espanol) + palabra[1..];
        });

    private static string Texto(IFeature f, string campo) =>
        f.Attributes.GetOptionalValue(campo) as string is { Length: > 0 } v
            ? v
            : throw new InvalidDataException($"Hay un distrito sin {campo}.");

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Palabra();
}
