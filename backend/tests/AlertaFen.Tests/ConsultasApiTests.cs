using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Domain.Capas;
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

    private sealed class TerritorioFalso(EvaluacionTerritorio? e) : ITerritorioRepositorio
    {
        public Task<EvaluacionTerritorio?> EvaluarAsync(Geometry g, CancellationToken ct) => Task.FromResult(e);
    }

    private sealed class FuenteFalsa(Capa capa, Func<ResultadoCapa> respuesta) : IFuenteCapa
    {
        public string CapaId => capa.Id;
        public Task<ResultadoCapa> ConsultarAsync(Geometry g, double? p, CancellationToken ct) => Task.FromResult(respuesta());
    }
}
