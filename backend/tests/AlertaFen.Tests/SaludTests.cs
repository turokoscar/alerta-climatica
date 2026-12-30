using System.Text.Json;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Consultas;
using AlertaFen.Application.Errores;
using AlertaFen.Application.Salud;
using AlertaFen.Domain.Salud;
using AlertaFen.Infrastructure.Fuentes.Cdc;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class SaludTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 30, 15, 0, 0, TimeSpan.Zero);

    // ---- Lectura de la página ----

    private static Dictionary<string, JsonElement> Valores(
        string titulo = "Casos de leptospirosis según semana epidemiológica - Perú, 2026*", string distritos = Dos, string pie = Pie)
    {
        static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;
        static string Tabla(string datos) => "{\"x\":{\"tag\":{\"attribs\":{\"data\":" + datos + "}}}}";
        return new()
        {
            [LectorSalaDiaria.TituloDistritos] = J("\"Indicadores de leptospirosis por distrito - Perú, 2026*\""),
            [LectorSalaDiaria.TituloSemanas] = J(JsonSerializer.Serialize(titulo)),
            [LectorSalaDiaria.Pie] = J(JsonSerializer.Serialize(pie)),
            [LectorSalaDiaria.Distritos] = J(Tabla(distritos)),
            [LectorSalaDiaria.Semanas] = J(Tabla("""{"1":[3,0],"2":[5,1],"3":[0,0],"Departamento":["ICA","JUNIN"],"Total":[8,1]}"""))
        };
    }

    private const string Pie = "Fuente: MINSA.\n(*) Hasta el 9 de diciembre del 2026  Hora de corte: 08:00";
    private const string Dos =
        """{"Departamento":["ICA","JUNIN"],"Provincia":["NAZCA","HUANCAYO"],"Distrito":["NAZCA","SAN PEDRO DE SAÑO****"],"Casos**":[37,1]}""";

    [Fact]
    public void Lee_los_casos_por_distrito_y_por_semana()
    {
        var r = LectorSalaDiaria.Leer("leptospirosis", Valores(), Ahora);
        Assert.Equal((2026, new DateOnly(2026, 12, 9)), (r.Anio, r.Corte));
        Assert.Equal(37, r.PorDistrito[ClaveDistrito.De("Ica", "Nasca", "Nasca")]);
        Assert.Equal(1, r.PorDistrito[ClaveDistrito.De("Junín", "Huancayo", "San Pedro de Saño")]);
        Assert.Equal([3, 5, 0], r.PorSemana["ICA"]);
    }

    [Fact]
    public void Acepta_una_tabla_de_una_sola_fila() =>
        Assert.Single(LectorSalaDiaria.Leer("leptospirosis", Valores(
            distritos: """{"Departamento":"ICA","Provincia":"ICA","Distrito":"ICA","Casos**":2}"""), Ahora).PorDistrito);

    [Fact]
    public void No_acepta_datos_de_otra_enfermedad_ni_sin_fecha()
    {
        Assert.Throws<InvalidDataException>(() => LectorSalaDiaria.Leer("dengue", Valores(), Ahora));
        Assert.Throws<InvalidDataException>(() => LectorSalaDiaria.Leer("leptospirosis", Valores(titulo: "Casos de dengue - Perú, 2026*"), Ahora));
        Assert.Throws<InvalidDataException>(() => LectorSalaDiaria.Leer("leptospirosis", Valores(titulo: "Casos de leptospirosis - Perú, 2025*"), Ahora));
        Assert.Throws<InvalidDataException>(() => LectorSalaDiaria.Leer("leptospirosis", Valores(pie: "Fuente: MINSA."), Ahora));
    }

    // ---- Consulta ----

    private static Task<SaludRespuesta> Consultar(string distrito, int diasDesdeCorte = 1, params int[] semanas)
    {
        var reporte = new ReporteSalud
        {
            Enfermedad = "dengue", Anio = 2026, Corte = new DateOnly(2026, 12, 30).AddDays(-diasDesdeCorte), ObtenidoEn = Ahora,
            PorDistrito = new() { ["ANCASH|HUARAZ|HUARAZ"] = 12 },
            PorSemana = new() { ["ANCASH"] = semanas, ["LIMA"] = [.. semanas.Select((_, i) => i < 6 ? 9 : 0)] }
        };
        var peru = new Peru(new("Áncash", distrito));
        return new SaludServicio(new(peru, Options.Create(new ConsultaOpciones())), peru, new Reportes(reporte), new Reloj())
            .ConsultarAsync(new(new Point(-77, -9), null), default);
    }

    [Fact]
    public async Task Suma_las_ultimas_cuatro_semanas_con_datos_en_el_pais()
    {
        // La sexta semana ya empezó aunque aquí no haya casos; la séptima y la octava aún no llegan.
        var e = Assert.Single((await Consultar("Huaraz", 1, 100, 50, 1, 2, 3, 0, 0, 0)).Enfermedades);
        Assert.Equal((12, 6, 4), (e.CasosDistrito, e.CasosRecientes, e.Semanas));
    }

    [Fact]
    public async Task En_enero_dice_cuantas_semanas_hay()
    {
        var e = (await Consultar("Huaraz", 1, 5, 7)).Enfermedades[0];
        Assert.Equal((12, 2), (e.CasosRecientes, e.Semanas));
    }

    [Fact]
    public async Task Un_distrito_que_no_figura_no_se_informa_como_cero() =>
        Assert.Null((await Consultar("Otro", 1, 5)).Enfermedades[0].CasosDistrito);

    [Fact]
    public async Task Un_reporte_de_hace_mas_de_un_mes_no_se_muestra() =>
        await Assert.ThrowsAsync<FuenteNoDisponibleException>(() => Consultar("Huaraz", 31, 5));

    private sealed class Reportes(params ReporteSalud[] lista) : IReportesSalud
    {
        public Task<IReadOnlyList<ReporteSalud>> LeerAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ReporteSalud>>(lista);
        public Task GuardarAsync(IReadOnlyList<ReporteSalud> r, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Peru((string Departamento, string Distrito) l) : ITerritorioRepositorio
    {
        public Task<EvaluacionTerritorio?> EvaluarAsync(Geometry g, CancellationToken ct) => Task.FromResult<EvaluacionTerritorio?>(new(true, 0));
        public Task<Lugar?> UbicarAsync(Geometry g, CancellationToken ct) => Task.FromResult<Lugar?>(new(l.Distrito, "Huaraz", l.Departamento, false));
        public Task<IReadOnlyList<DistritoEnLista>> ListarDistritosAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<DistritoConLimite?> DistritoAsync(string u, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Reloj : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Ahora;
    }
}
