using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Infrastructure.Fuentes.Provias;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class ViasTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly object Punto = new { type = "Point", coordinates = new[] { -80.0, -4.5 } };
    private readonly Reloj _reloj = new();
    private readonly Servidor _servidor = new();

    private HttpClient Cliente(bool dentro = true) =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.Configure<AvisosOpciones>(o => o.IngestaActiva = false);
            s.RemoveAll<ITerritorioRepositorio>();
            s.AddSingleton<ITerritorioRepositorio>(new Territorio(dentro));
            s.AddSingleton<TimeProvider>(_reloj);
            s.AddHttpClient(FuenteProvias.Cliente).ConfigurePrimaryHttpMessageHandler(() => _servidor);
        })).CreateClient();

    private static async Task<(HttpStatusCode, JsonElement)> Enviar(HttpClient c, object? geometria = null)
    {
        var r = await c.PostAsJsonAsync("/api/v1/vias", new { geometria = geometria ?? Punto });
        return (r.StatusCode, await r.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Muestra_primero_las_cerradas_y_omite_lejanas_obras_preventivas_y_paso_normal()
    {
        var (estado, json) = await Enviar(Cliente());
        Assert.Equal(HttpStatusCode.OK, estado);
        var lista = json.GetProperty("emergencias").EnumerateArray().ToList();
        Assert.Equal(["PUENTE QUIROZ", "CERCA", "RARO"], lista.Select(e => e.GetProperty("sector").GetString()));
        Assert.Equal(["interrumpido", "restringido", "por_confirmar"], lista.Select(e => e.GetProperty("paso").GetString()));
        Assert.Equal("2026-12-08", lista[0].GetProperty("fecha").GetString());
        Assert.InRange(lista[0].GetProperty("distanciaMetros").GetInt32(), 11_000, 11_200);
        Assert.Equal("DERRUMBE", lista[1].GetProperty("tipo").GetString());
    }

    [Fact]
    public async Task Dentro_de_la_zona_la_distancia_es_cero()
    {
        var zona = new { type = "Polygon", coordinates = new[] { new[] { new[] { -80.05, -4.55 }, [-79.95, -4.55], [-79.95, -4.45], [-80.05, -4.45], [-80.05, -4.55] } } };
        var (_, json) = await Enviar(Cliente(), zona);
        Assert.Contains(json.GetProperty("emergencias").EnumerateArray(), e => e.GetProperty("distanciaMetros").GetInt32() == 0);
    }

    [Fact]
    public async Task La_ubicacion_no_se_envia_y_una_descarga_sirve_para_todos()
    {
        var c = Cliente();
        await Task.WhenAll(Enviar(c), Enviar(c), c.GetAsync("/api/v1/vias"));
        var url = Assert.Single(_servidor.Consultas);
        Assert.DoesNotContain("-80", url);
        Assert.Contains("idTipoAdministracion=1_2_3", url);
    }

    [Theory]
    [InlineData("""{"success":true,"data":[]}""")] // Así responde cuando le falta un parámetro.
    [InlineData("""{"success":false,"data":null}""")]
    [InlineData("<html>Error</html>")]
    public async Task Una_lista_vacia_es_una_falla_y_no_una_buena_noticia(string cuerpo)
    {
        _servidor.Cuerpo = cuerpo;
        var (estado, json) = await Enviar(Cliente());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Equal("fuente_no_disponible", json.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Si_la_fuente_cae_usa_la_copia_marcada_y_la_descarta_al_dia()
    {
        var c = Cliente();
        await Enviar(c);
        _servidor.Cuerpo = "{}";
        _reloj.Ahora += TimeSpan.FromHours(2);
        var (_, json) = await Enviar(c);
        Assert.True(json.GetProperty("desactualizado").GetBoolean());
        Assert.Equal(3, json.GetProperty("emergencias").GetArrayLength());
        await Enviar(c);
        Assert.Equal(2, _servidor.Consultas.Count); // Tras una falla espera un minuto.

        _reloj.Ahora += TimeSpan.FromHours(23);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Enviar(c)).Item1);
    }

    [Fact]
    public async Task Fuera_del_Peru_no_responde() =>
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Enviar(Cliente(dentro: false))).Item1);

    private sealed class Reloj : TimeProvider
    {
        public DateTimeOffset Ahora { get; set; } = new(2026, 12, 29, 15, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Ahora;
    }

    private sealed class Territorio(bool dentro) : ITerritorioRepositorio
    {
        public Task<EvaluacionTerritorio?> EvaluarAsync(Geometry g, CancellationToken ct) => Task.FromResult<EvaluacionTerritorio?>(new(dentro, 1));
        public Task<Lugar?> UbicarAsync(Geometry g, CancellationToken ct) => Task.FromResult<Lugar?>(null);
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public List<string> Consultas { get; } = [];
        public string Cuerpo { get; set; } = JsonSerializer.Serialize(new
        {
            success = true,
            data = new[]
            {
                E("02", -4.51, "DERRUMBE\r\n", "CERCA"), E("03", -4.6, "COLAPSO DE PUENTE", "PUENTE QUIROZ"), E("09", -4.55, "HUAICO", "RARO"),
                E("03", -5.5, "HUAICO", "LEJOS"), E("01", -4.5, "HUAICO", "NORMAL"), E("02", -4.5, "OTROS TRABAJOS DE PREVENCIÓN", "OBRA"), E("02", 0, "HUAICO", "SIN PUNTO")
            }
        });

        private static object E(string paso, double lat, string tipo, string sector) => new
        {
            CodigoCondicionTransito = paso, Latitud = lat, Longitud = lat == 0 ? 0 : -80.0, Ruta = "PE-1NL", Sector = sector, TipoEmergencia = tipo, Fecha = "08/12/2026"
        };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            lock (Consultas) Consultas.Add(r.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Cuerpo, Encoding.UTF8, "application/json") });
        }
    }
}
