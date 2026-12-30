using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Avisos;
using AlertaFen.Application.Clima;
using AlertaFen.Infrastructure.Fuentes.OpenMeteo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class ClimaTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly object Punto = new { type = "Point", coordinates = new[] { -77.028234, -12.043178 } };

    // 28/12/2026, 22:30 en el Perú; en UTC ya es 29.
    private static readonly DateTimeOffset Noche = new(2026, 12, 29, 3, 30, 0, TimeSpan.Zero);

    private HttpClient Cliente(Servidor servidor, bool dentro = true) =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.Configure<AvisosOpciones>(o => o.IngestaActiva = false);
            s.RemoveAll<ITerritorioRepositorio>();
            s.AddSingleton<ITerritorioRepositorio>(new Territorio(dentro));
            s.RemoveAll<IFuenteCapa>();
            s.AddSingleton<TimeProvider>(new Reloj());
            s.AddHttpClient(FuenteOpenMeteo.Cliente).ConfigurePrimaryHttpMessageHandler(() => servidor);
        })).CreateClient();

    private static async Task<(HttpStatusCode, JsonElement)> Enviar(HttpClient c, object geometria)
    {
        var r = await c.PostAsJsonAsync("/api/v1/clima", new { geometria });
        return (r.StatusCode, await r.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task Resume_el_dia_del_Peru_y_los_tramos_cruzan_la_medianoche()
    {
        var (estado, json) = await Enviar(Cliente(new()), Punto);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal("2026-12-28", json.GetProperty("fecha").GetString());
        Assert.Equal(20, json.GetProperty("maxima").GetInt32()); // 19,5 sube.
        Assert.Equal(-3, json.GetProperty("minima").GetInt32());
        Assert.Equal("lluvia", json.GetProperty("cielo").GetString());

        var tramos = json.GetProperty("tramos").EnumerateArray().ToList();
        Assert.Equal([(22, 1), (1, 4), (4, 7)], tramos.Select(t => (t.GetProperty("desde").GetInt32(), t.GetProperty("hasta").GetInt32())));
        // Horas 23, 24 y 25 del arreglo: temperatura igual al índice, 0,1 mm cada una y tormenta en la 24.
        Assert.Equal(24, tramos[0].GetProperty("temperatura").GetInt32());
        Assert.Equal(0.3, tramos[0].GetProperty("lluviaMm").GetDouble());
        Assert.Equal("tormenta", tramos[0].GetProperty("cielo").GetString());
        Assert.Equal("nublado", tramos[1].GetProperty("cielo").GetString());
    }

    [Fact]
    public async Task Solo_salen_coordenadas_redondeadas_y_la_copia_evita_repetir()
    {
        var servidor = new Servidor();
        var c = Cliente(servidor);
        await Enviar(c, Punto);
        await Enviar(c, new { type = "Point", coordinates = new[] { -77.0271, -12.0412 } }); // Misma celda.
        var zona = new { type = "Polygon", coordinates = new[] { new[] { new[] { -76.01234, -11.01234 }, [-75.98765, -11.01234], [-75.98765, -10.98765], [-76.01234, -11.01234] } } };
        await Enviar(c, zona);

        Assert.Equal(2, servidor.Consultas.Count);
        Assert.Contains("latitude=-12.04&longitude=-77.03&", servidor.Consultas[0]);
        Assert.Matches(@"latitude=-1[01]\.\d\d&longitude=-7[56]\.\d\d&", servidor.Consultas[1]);
    }

    [Fact]
    public async Task Si_la_fuente_cae_lo_dice_y_los_avisos_siguen()
    {
        var c = Cliente(new() { Estado = HttpStatusCode.InternalServerError });
        var (estado, json) = await Enviar(c, Punto);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Equal("fuente_no_disponible", json.GetProperty("codigo").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/api/v1/consultas", new { geometria = Punto })).StatusCode);
    }

    [Fact]
    public async Task Fuera_del_Peru_no_consulta_a_la_fuente()
    {
        var servidor = new Servidor();
        var (estado, _) = await Enviar(Cliente(servidor, dentro: false), Punto);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, estado);
        Assert.Empty(servidor.Consultas);
    }

    [Theory]
    [InlineData(1, Cielo.Despejado)]
    [InlineData(48, Cielo.Niebla)]
    [InlineData(57, Cielo.Llovizna)]
    [InlineData(82, Cielo.Lluvia)]
    [InlineData(86, Cielo.Nieve)]
    [InlineData(99, Cielo.Tormenta)]
    public void Traduce_los_codigos(int codigo, Cielo cielo) => Assert.Equal(cielo, FuenteOpenMeteo.ACielo(codigo));

    private sealed class Reloj : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Noche;
    }

    private sealed class Territorio(bool dentro) : ITerritorioRepositorio
    {
        public Task<EvaluacionTerritorio?> EvaluarAsync(Geometry g, CancellationToken ct) =>
            Task.FromResult<EvaluacionTerritorio?>(new(dentro, 1));
        public Task<Lugar?> UbicarAsync(Geometry g, CancellationToken ct) => Task.FromResult<Lugar?>(null);
        public Task<IReadOnlyList<DistritoEnLista>> ListarDistritosAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<DistritoConLimite?> DistritoAsync(string u, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public HttpStatusCode Estado { get; init; } = HttpStatusCode.OK;
        public List<string> Consultas { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Consultas.Add(r.RequestUri!.Query);
            var inicio = new DateTime(2026, 12, 28);
            var json = JsonSerializer.Serialize(new
            {
                daily = new
                {
                    time = new[] { "2026-12-28", "2026-12-29" }, weather_code = new[] { 61, 3 },
                    temperature_2m_max = new[] { 19.5, 1 }, temperature_2m_min = new[] { -3.2, 1 }, precipitation_sum = new[] { 22.04, 0 }
                },
                hourly = new
                {
                    time = Enumerable.Range(0, 48).Select(h => inicio.AddHours(h).ToString("yyyy-MM-ddTHH:mm")),
                    weather_code = Enumerable.Range(0, 48).Select(h => h == 24 ? 95 : 3),
                    temperature_2m = Enumerable.Range(0, 48).Select(h => (double)h),
                    precipitation = Enumerable.Repeat(0.1, 48)
                }
            });
            return Task.FromResult(new HttpResponseMessage(Estado) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }
}
