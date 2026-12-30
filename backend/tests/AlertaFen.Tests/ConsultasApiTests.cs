using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Territorio;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class ConsultasApiTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly object Punto = new { type = "Point", coordinates = new[] { -77.0282, -12.0432 } };

    private HttpClient Cliente(EvaluacionTerritorio? evaluacion, params IFuenteCapa[] fuentes) =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.Configure<AvisosOpciones>(o => o.IngestaActiva = false); // Sin red ni base de datos.
            s.RemoveAll<ITerritorioRepositorio>();
            s.AddSingleton<ITerritorioRepositorio>(new TerritorioFalso(evaluacion));
            s.RemoveAll<IFuenteCapa>();
            foreach (var f in fuentes) s.AddSingleton(f);
        })).CreateClient();

    private static async Task<(HttpStatusCode, JsonElement)> Enviar(HttpClient c, object geometria, double? precision = null)
    {
        var r = await c.PostAsJsonAsync("/api/v1/consultas", new { geometria, precisionMetros = precision });
        return (r.StatusCode, await r.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Sin_adaptadores_todas_las_capas_salen_no_disponibles()
    {
        var (estado, json) = await Enviar(Cliente(new(true, 0)), Punto);

        Assert.Equal(HttpStatusCode.OK, estado);
        var resultados = json.GetProperty("resultados").EnumerateArray().ToList();
        Assert.Equal(CatalogoCapas.Todas.Count, resultados.Count);
        Assert.All(resultados, r => Assert.Equal("no_disponible", r.GetProperty("estado").GetString()));
        Assert.Contains("no significa que no haya peligro", json.GetProperty("advertencia").GetString());
    }

    [Fact]
    public async Task Incluye_el_nombre_del_lugar_y_su_falla_no_impide_responder()
    {
        var c = fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.Configure<AvisosOpciones>(o => o.IngestaActiva = false);
            s.RemoveAll<IFuenteCapa>();
            s.AddSingleton<ITerritorioRepositorio>(new TerritorioFalso(new(true, 0), new("Contumazá", "Contumazá", "Cajamarca", true)));
        })).CreateClient();
        var (_, json) = await Enviar(c, Punto);
        Assert.Equal("Cajamarca", json.GetProperty("lugar").GetProperty("departamento").GetString());
        Assert.True(json.GetProperty("lugar").GetProperty("otros").GetBoolean());

        var (estado, sinNombre) = await Enviar(Cliente(new(true, 0)), Punto);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(JsonValueKind.Null, sinNombre.GetProperty("lugar").ValueKind);
    }

    [Theory]
    [InlineData("SAN JUAN DE LURIGANCHO", "San Juan de Lurigancho")]
    [InlineData("LA LIBERTAD", "La Libertad")]
    [InlineData("QUISQUI (KICHKI)", "Quisqui (Kichki)")]
    [InlineData("ANCO_HUALLO", "Anco Huallo")]
    [InlineData("RUPA-RUPA", "Rupa-Rupa")]
    [InlineData("SAN MARTIN DE PORRES", "San Martín de Porres")]
    [InlineData("FERREÑAFE", "Ferreñafe")]
    public void Escribe_los_nombres_en_minusculas(string fuente, string esperado) =>
        Assert.Equal(esperado, CargadorDistritos.NombrePropio(fuente));

    [Fact]
    public async Task La_falla_de_una_fuente_no_afecta_a_las_demas()
    {
        var buena = new FuenteFalsa(CatalogoCapas.InundacionFluvial, () =>
            ResultadoCapa.ConDato(CatalogoCapas.InundacionFluvial, [new(4, "Alto")], DateTimeOffset.UtcNow));
        var mala = new FuenteFalsa(CatalogoCapas.Lluvia24h, () => throw new HttpRequestException("caída"));

        var (estado, json) = await Enviar(Cliente(new(true, 0), buena, mala), Punto);

        Assert.Equal(HttpStatusCode.OK, estado);
        var porTema = json.GetProperty("resultados").EnumerateArray().ToDictionary(r => r.GetProperty("tema").GetString()!);
        Assert.Equal("ok", porTema["inundacion_fluvial"].GetProperty("estado").GetString());
        Assert.Equal("Alto", porTema["inundacion_fluvial"].GetProperty("niveles")[0].GetProperty("etiqueta").GetString());
        Assert.Equal("no_disponible", porTema["lluvia_24h"].GetProperty("estado").GetString());
    }

    [Fact]
    public async Task Los_avisos_no_esperan_ni_consultan_al_terreno()
    {
        var terreno = new FuenteFalsa(CatalogoCapas.InundacionFluvial, () => throw new InvalidOperationException("no debía consultarse"));
        var consultada = false;
        var aviso = new FuenteFalsa(CatalogoCapas.Lluvia24h, () =>
        {
            consultada = true;
            return ResultadoCapa.NoDisponible(CatalogoCapas.Lluvia24h);
        });
        var c = Cliente(new(true, 0), terreno, aviso);

        async Task<List<string?>> Tipos(string tipo)
        {
            var r = await c.PostAsJsonAsync("/api/v1/consultas", new { geometria = Punto, tipo });
            var json = await r.Content.ReadFromJsonAsync<JsonElement>();
            return [.. json.GetProperty("resultados").EnumerateArray().Select(x => x.GetProperty("tipo").GetString())];
        }

        Assert.Equal(["aviso", "aviso"], await Tipos("aviso"));
        Assert.True(consultada);
        consultada = false;
        Assert.Equal(["terreno", "terreno", "terreno"], await Tipos("terreno"));
        Assert.False(consultada);
    }

    [Fact]
    public async Task Rechaza_un_lugar_fuera_del_Peru()
    {
        var (estado, json) = await Enviar(Cliente(new(false, 0)), Punto);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, estado);
        Assert.Equal("fuera_del_peru", json.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Sin_limite_nacional_no_acepta_consultas()
    {
        var (estado, _) = await Enviar(Cliente(null), Punto);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
    }

    [Fact]
    public async Task Rechaza_un_area_excesiva()
    {
        var (_, json) = await Enviar(Cliente(new(true, 501)), Punto);
        Assert.Equal("area_excesiva", json.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Rechaza_un_poligono_que_se_cruza()
    {
        var mono = new
        {
            type = "Polygon",
            coordinates = new[] { new[] { new[] { -77.0, -12.0 }, [-76.9, -12.1], [-76.9, -12.0], [-77.0, -12.1], [-77.0, -12.0] } }
        };
        var (_, json) = await Enviar(Cliente(new(true, 1)), mono);
        Assert.Equal("poligono_invalido", json.GetProperty("codigo").GetString());
    }

    [Theory]
    [InlineData(-200, -12, null, "coordenadas_invalidas")]
    [InlineData(-77, -12, 9000d, "precision_invalida")]
    public async Task Rechaza_datos_fuera_de_rango(double lon, double lat, double? precision, string codigo)
    {
        var (_, json) = await Enviar(Cliente(new(true, 0)), new { type = "Point", coordinates = new[] { lon, lat } }, precision);
        Assert.Equal(codigo, json.GetProperty("codigo").GetString());
    }

    [Theory]
    [InlineData("""{"type":"Punto"}""")]
    [InlineData("""{"type":"Point","coordinates":["a","b"]}""")]
    [InlineData("""{"type":"Polygon","coordinates":[[[-77,-12],[-76,-12]]]}""")]
    [InlineData("\"texto\"")]
    public async Task Rechaza_un_GeoJSON_mal_formado(string geoJson)
    {
        var (estado, _) = await Enviar(Cliente(new(true, 0)), JsonSerializer.Deserialize<JsonElement>(geoJson));
        Assert.Equal(HttpStatusCode.BadRequest, estado);
    }

    private sealed class TerritorioFalso(EvaluacionTerritorio? e, Lugar? lugar = null) : ITerritorioRepositorio
    {
        public Task<EvaluacionTerritorio?> EvaluarAsync(Geometry g, CancellationToken ct) => Task.FromResult(e);
        public Task<Lugar?> UbicarAsync(Geometry g, CancellationToken ct) => lugar is null
            ? throw new InvalidOperationException("sin distritos")
            : Task.FromResult<Lugar?>(lugar);
        public Task<IReadOnlyList<DistritoEnLista>> ListarDistritosAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DistritoEnLista>>([new("200210", "Suyo", "Ayabaca", "Piura")]);
        public Task<DistritoConLimite?> DistritoAsync(string u, CancellationToken ct) =>
            Task.FromResult(u == "200210" ? new DistritoConLimite("Suyo", "Ayabaca", "Piura", Suyo) : null);
    }

    private static readonly MultiPolygon Suyo = new([new Polygon(new([new(-80, -4.6), new(-79.9, -4.6), new(-79.9, -4.5), new(-80, -4.6)]))]);

    [Fact]
    public async Task Consulta_un_distrito_por_su_ubigeo_sin_los_topes_de_una_zona_dibujada()
    {
        Geometry? recibida = null;
        var fuente = new FuenteFalsa(CatalogoCapas.Lluvia24h, () => ResultadoCapa.NoDisponible(CatalogoCapas.Lluvia24h), g => recibida = g);
        var c = Cliente(new(true, 24_000), fuente);

        var r = await c.PostAsJsonAsync("/api/v1/consultas", new { ubigeo = "200210" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Suyo", json.GetProperty("lugar").GetProperty("distrito").GetString());
        Assert.False(json.GetProperty("lugar").GetProperty("otros").GetBoolean());
        Assert.IsType<MultiPolygon>(recibida);
    }

    [Fact]
    public async Task Entrega_la_lista_y_el_limite_de_los_distritos()
    {
        var c = Cliente(new(true, 0));
        var lista = await c.GetAsync("/api/v1/distritos");
        Assert.True(lista.Headers.CacheControl!.Public);
        Assert.Equal("200210", (await lista.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("ubigeo").GetString());

        var limite = await c.PostAsJsonAsync("/api/v1/distritos/limite", new { ubigeo = "200210" });
        var json = await limite.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("MultiPolygon", json.GetProperty("geometria").GetProperty("type").GetString());
    }

    [Theory]
    [InlineData("/api/v1/distritos/limite", "{\"ubigeo\":\"999999\"}", "distrito_desconocido")]
    [InlineData("/api/v1/distritos/limite", "{}", "distrito_desconocido")]
    [InlineData("/api/v1/consultas", "{\"ubigeo\":\"\"}", "distrito_desconocido")]
    [InlineData("/api/v1/consultas", "{\"ubigeo\":\"200210\",\"geometria\":{\"type\":\"Point\",\"coordinates\":[-77,-12]}}", "lugar_ambiguo")]
    public async Task Rechaza_un_distrito_que_no_existe(string ruta, string cuerpo, string codigo)
    {
        var r = await Cliente(new(true, 0)).PostAsync(ruta, new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Equal(codigo, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }

    private sealed class FuenteFalsa(Capa capa, Func<ResultadoCapa> respuesta, Action<Geometry>? alConsultar = null) : IFuenteCapa
    {
        public string CapaId => capa.Id;
        public Task<ResultadoCapa> ConsultarAsync(Geometry g, double? p, CancellationToken ct)
        {
            alConsultar?.Invoke(g);
            return Task.FromResult(respuesta());
        }
    }
}
