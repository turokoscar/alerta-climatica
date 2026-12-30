using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AlertaFen.Domain.Salud;

namespace AlertaFen.Infrastructure.Fuentes.Cdc;

/// <summary>Interpreta las tablas de la sala diaria. Ante cualquier cambio de formato lanza un error: es mejor no mostrar nada.</summary>
public static partial class LectorSalaDiaria
{
    public const string Distritos = "tab-tbl_dis", Semanas = "tab-tbl_casos_sem", Pie = "tab-foot_tbl_dis",
        TituloDistritos = "tab-tit_tbl_dis", TituloSemanas = "tab-tit_casos_sem";

    public static readonly IReadOnlyList<string> Salidas = [Distritos, Semanas, Pie, TituloDistritos, TituloSemanas];

    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-PE");

    public static ReporteSalud Leer(string enfermedad, IReadOnlyDictionary<string, JsonElement> valores, DateTimeOffset ahora)
    {
        // La página responde con otra enfermedad si el pedido no se procesó: el título lo delata.
        var anio = Anio(valores[TituloDistritos], enfermedad);
        if (Anio(valores[TituloSemanas], enfermedad) != anio) throw new InvalidDataException("Las tablas son de años distintos.");
        var fecha = Corte().Match(valores[Pie].GetString() ?? "");
        if (!fecha.Success) throw new InvalidDataException("Falta la fecha de corte.");
        var corte = DateOnly.ParseExact(fecha.Value, "d 'de' MMMM 'del' yyyy", Espanol);

        var d = Tabla(valores[Distritos]);
        var (dep, prov, dist, casos) = (Columna(d, "Departamento"), Columna(d, "Provincia"), Columna(d, "Distrito"), Columna(d, "Casos**"));
        var porDistrito = new Dictionary<string, int>();
        for (var i = 0; i < dep.Count; i++)
        {
            var clave = ClaveDistrito.De(dep[i].GetString()!, prov[i].GetString()!, dist[i].GetString()!);
            porDistrito[clave] = porDistrito.GetValueOrDefault(clave) + casos[i].GetInt32();
        }

        var s = Tabla(valores[Semanas]);
        var semanas = Enumerable.Range(1, 53).Select(n => n.ToString(CultureInfo.InvariantCulture))
            .TakeWhile(n => s.TryGetProperty(n, out _)).Select(n => Columna(s, n)).ToList();
        var porSemana = Columna(s, "Departamento")
            .Select((x, i) => (Nombre: ClaveDistrito.Nombre(x.GetString()!), Casos: semanas.Select(c => c[i].GetInt32()).ToArray()))
            .ToDictionary(x => x.Nombre, x => x.Casos);

        if (porDistrito.Count == 0 || porSemana.Count == 0 || semanas.Count == 0) throw new InvalidDataException("Tablas vacías.");
        return new() { Enfermedad = enfermedad, Anio = anio, Corte = corte, ObtenidoEn = ahora, PorDistrito = porDistrito, PorSemana = porSemana };
    }

    private static int Anio(JsonElement titulo, string enfermedad)
    {
        var t = titulo.GetString() ?? "";
        var m = AnioFinal().Match(t);
        return m.Success && t.Contains(enfermedad, StringComparison.OrdinalIgnoreCase)
            ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)
            : throw new InvalidDataException($"El título no corresponde a {enfermedad}.");
    }

    private static JsonElement Tabla(JsonElement salida) =>
        salida.GetProperty("x").GetProperty("tag").GetProperty("attribs").GetProperty("data");

    // Con una sola fila, la página envía el valor suelto en vez de una lista.
    private static IReadOnlyList<JsonElement> Columna(JsonElement tabla, string nombre)
    {
        var c = tabla.GetProperty(nombre);
        return c.ValueKind == JsonValueKind.Array ? [.. c.EnumerateArray()] : [c];
    }

    [GeneratedRegex(@"(\d{4})\*?\s*$")]
    private static partial Regex AnioFinal();

    [GeneratedRegex(@"\d{1,2} de \p{L}+ del \d{4}")]
    private static partial Regex Corte();
}
