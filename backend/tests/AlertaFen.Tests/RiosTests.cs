using System.Net;
using System.Text;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Consultas;
using AlertaFen.Application.Errores;
using AlertaFen.Application.Rios;
using AlertaFen.Infrastructure.Fuentes.Senamhi;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class RiosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 30, 15, 0, 0, TimeSpan.Zero);
    private static readonly Sitio Lejos = new("LEJOS", -12, -77);

    // ---- Consulta ----

    private static AvisoRio Aviso(string rio, int nivel, Sitio estacion, params Sitio[] poblados) =>
        new(1, rio, nivel, Ahora.AddHours(-5), Ahora.AddHours(5), Ahora.AddHours(-5), estacion, poblados);

    private static Task<RiosRespuesta> Consultar(CopiaRios? copia, Geometry? lugar = null, double? precision = null) =>
        new RiosServicio(new(new Peru(), Options.Create(new ConsultaOpciones())), new Copia(copia), new Reloj())
            .ConsultarAsync(new(lugar ?? new Point(-80.63, -5.19), precision), default);

    private static Task<RiosRespuesta> Consultar(params AvisoRio[] avisos) => Consultar(new CopiaRios(Ahora, avisos));

    [Fact]
    public async Task Busca_por_la_estacion_y_por_los_poblados()
    {
        var r = await Consultar(
            Aviso("CERCA", 2, new("PUENTE", -5.19, -80.62)),
            Aviso("POBLADO", 4, Lejos, new("B", -5.29, -80.63), new("A", -5.24, -80.63)),
            Aviso("OTRO", 4, Lejos, Lejos));

        Assert.Equal(["POBLADO", "CERCA"], r.Avisos.Select(a => a.Rio)); // Primero el más grave.
        Assert.Equal("A", r.Avisos[0].Poblado!.Nombre);
        Assert.InRange(r.Avisos[0].Poblado!.DistanciaMetros, 5500, 5630);
        Assert.InRange(r.Avisos[1].Estacion.DistanciaMetros, 1080, 1120); // 0,01° de longitud a esta latitud.
        Assert.Null(r.Avisos[1].Poblado);
    }

    [Fact]
    public async Task De_cada_rio_muestra_el_aviso_mas_grave_y_luego_el_mas_cercano()
    {
        var r = await Consultar(
            Aviso("PIURA", 2, new("MODERADO", -5.19, -80.63)),
            Aviso("PIURA", 4, new("LEJANO", -5.29, -80.63)),
            Aviso("PIURA", 4, new("CERCANO", -5.24, -80.63)));
        Assert.Equal("CERCANO", Assert.Single(r.Avisos).Estacion.Nombre);
    }

    [Fact]
    public async Task En_una_zona_mide_desde_el_borde()
    {
        var zona = new Polygon(new([new(-80.7, -5.3), new(-80.6, -5.3), new(-80.6, -5.2), new(-80.7, -5.2), new(-80.7, -5.3)]));
        var r = await Consultar(new(Ahora, [Aviso("X", 3, new("DENTRO", -5.25, -80.65), new Sitio("NORTE", -5.19, -80.65))]), zona);
        Assert.Equal(0, r.Avisos[0].Estacion.DistanciaMetros);
        Assert.InRange(r.Avisos[0].Poblado!.DistanciaMetros, 1100, 1120);
    }

    [Fact]
    public async Task El_error_del_GPS_amplia_la_busqueda()
    {
        var copia = new CopiaRios(Ahora, [Aviso("X", 3, new("E", -5.19 - 0.2, -80.63))]); // A 22 km.
        Assert.Empty((await Consultar(copia)).Avisos);
        Assert.Single((await Consultar(copia, precision: 3000)).Avisos);
    }

    [Fact]
    public async Task Solo_muestra_los_que_rigen_ahora()
    {
        var a = Aviso("X", 3, new("E", -5.19, -80.63));
        Assert.Empty((await Consultar(a with { Fin = Ahora }, a with { Inicio = Ahora.AddHours(1) })).Avisos);
    }

    [Fact]
    public async Task Sin_lista_reciente_no_dice_que_no_hay_avisos()
    {
        await Assert.ThrowsAsync<FuenteNoDisponibleException>(() => Consultar((CopiaRios?)null));
        await Assert.ThrowsAsync<FuenteNoDisponibleException>(() => Consultar(new CopiaRios(Ahora.AddHours(-3), [])));
    }

    // ---- Lectura de la API ----

    private const string Lista = """
        {"status":true,"message":null,"data":[
          {"id":1,"waterBody":"PIURA","level":{"code":4},"startDate":"2026-12-29T20:00:00","endDate":"2026-12-30T16:00:00","station":{"name":"PUENTE EGUIGUREN","latitude":-5.18,"longitude":-80.62}},
          {"id":2,"waterBody":"NAPO","level":{"code":3},"startDate":"2026-12-29T20:00:00","endDate":"2026-12-30T16:00:00","station":{"name":"BELLAVISTA","latitude":-3.4,"longitude":-73}},
          {"id":3,"waterBody":"SIN SITIO","level":{"code":3},"startDate":"2026-12-29T20:00:00","endDate":"2026-12-30T16:00:00","station":{"name":"X","latitude":null,"longitude":null}}]}
        """;
    private const string Crecida = """
        {"status":true,"data":{"trend":"ascending","lastReading":{"date":"2026-12-29T20:00:00","value":1919.63},
          "populationCenters":[{"name":"CHATO CHICO","latitude":-5.36,"longitude":-80.66},{"name":"SIN SITIO","latitude":null,"longitude":null}]}}
        """;

    [Fact]
    public async Task Lee_las_crecidas_en_hora_del_Peru_y_omite_los_rios_bajos()
    {
        var api = new Api { ["active"] = Lista, ["1"] = Crecida, ["2"] = """{"status":true,"data":{"trend":"descending"}}""" };
        var rios = Crear(api);
        await rios.ActualizarAsync(default);

        var a = Assert.Single(rios.Actual!.Avisos);
        Assert.Equal(("PIURA", 4), (a.Rio, a.Nivel));
        Assert.Equal(new DateTimeOffset(2026, 12, 30, 21, 0, 0, TimeSpan.Zero), a.Fin);
        Assert.Equal(new DateTimeOffset(2026, 12, 30, 1, 0, 0, TimeSpan.Zero), a.MedidoEn);
        Assert.Equal("CHATO CHICO", Assert.Single(a.Poblados).Nombre);

        await rios.ActualizarAsync(default);
        Assert.Equal(["active", "1", "2", "active"], api.Pedidos); // El detalle se pide una sola vez.
    }

    [Fact]
    public async Task Si_falla_un_detalle_el_aviso_se_muestra_y_se_reintenta()
    {
        var api = new Api { ["active"] = Lista };
        var rios = Crear(api);
        await rios.ActualizarAsync(default);
        Assert.Equal(["PIURA", "NAPO"], rios.Actual!.Avisos.Select(a => a.Rio));
        Assert.Null(rios.Actual.Avisos[0].MedidoEn);

        api["1"] = Crecida;
        await rios.ActualizarAsync(default);
        Assert.NotNull(rios.Actual.Avisos[0].MedidoEn);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"status":false,"data":null}""")]
    public async Task Si_falla_la_lista_conserva_la_anterior(string? respuesta)
    {
        var api = new Api { ["active"] = Lista, ["1"] = Crecida };
        var rios = Crear(api);
        await rios.ActualizarAsync(default);
        var antes = rios.Actual;
        if (respuesta is null) api.Remove("active"); else api["active"] = respuesta;
        await Assert.ThrowsAnyAsync<Exception>(() => rios.ActualizarAsync(default));
        Assert.Same(antes, rios.Actual);
    }

    private static RiosSenamhi Crear(Api api) => new(new Fabrica(api), new Reloj(), NullLogger<RiosSenamhi>.Instance);

    private sealed class Api : Dictionary<string, string>
    {
        public List<string> Pedidos { get; } = [];
    }

    private sealed class Fabrica(Api api) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new("https://prueba/api/") };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            var clave = r.RequestUri!.Segments[^1];
            api.Pedidos.Add(clave);
            return Task.FromResult(api.TryGetValue(clave, out var json)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }

    private sealed class Copia(CopiaRios? actual) : ICopiaRios
    {
        public CopiaRios? Actual => actual;
    }

    private sealed class Peru : ITerritorioRepositorio
    {
        public Task<EvaluacionTerritorio?> EvaluarAsync(Geometry g, CancellationToken ct) => Task.FromResult<EvaluacionTerritorio?>(new(true, 0));
        public Task<Lugar?> UbicarAsync(Geometry g, CancellationToken ct) => Task.FromResult<Lugar?>(null);
        public Task<IReadOnlyList<DistritoEnLista>> ListarDistritosAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<DistritoConLimite?> DistritoAsync(string u, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Reloj : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Ahora;
    }
}
