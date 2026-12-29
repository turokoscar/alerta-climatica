using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AlertaFen.Application.Avisos;
using AlertaFen.Application.Mapa;
using AlertaFen.Infrastructure.Fuentes.Ingemmet;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AlertaFen.Tests;

public sealed class MapaTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    private HttpClient Cliente(Servidor? servidor = null, IReadOnlyList<FormaAviso>? formas = null) =>
        fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.Configure<AvisosOpciones>(o => o.IngestaActiva = false);
            s.AddSingleton<IMapaAvisos>(new Avisos(formas));
            s.AddSingleton<ICopiaTerreno>(new SinCopia());
            s.AddHttpClient(MapaIngemmet.Cliente).ConfigurePrimaryHttpMessageHandler(() => servidor ?? new());
        })).CreateClient();

    [Theory]
    [InlineData("terreno/inundacion_fluvial/12/1175/2184.png", HttpStatusCode.OK)]
    [InlineData("terreno/inundacion_fluvial/9/146/273.png", HttpStatusCode.NotFound)] // Demasiado lejos.
    [InlineData("terreno/inundacion_fluvial/14/4700/8736.png", HttpStatusCode.NotFound)] // Se amplía el nivel 13.
    [InlineData("terreno/inundacion_fluvial/12/2000/1500.png", HttpStatusCode.NotFound)] // Europa.
    [InlineData("terreno/lluvia_24h/12/1175/2184.png", HttpStatusCode.NotFound)]
    [InlineData("avisos/movimientos_masa/8/73/136", HttpStatusCode.NotFound)]
    [InlineData("avisos/lluvia_24h/8/73/136", HttpStatusCode.ServiceUnavailable)] // Sin copia de hoy no se muestra vacío.
    public async Task Atiende_solo_capas_y_cuadros_del_Peru(string ruta, HttpStatusCode esperado) =>
        Assert.Equal(esperado, (await Cliente().GetAsync($"/api/v1/mapa/{ruta}")).StatusCode);

    [Fact]
    public async Task Un_aviso_que_no_cruza_el_cuadro_sale_vacio()
    {
        var r = await Cliente(formas: []).GetAsync("/api/v1/mapa/avisos/lluvia_24h/8/73/136");
        Assert.Equal("[]", await r.Content.ReadAsStringAsync());
        Assert.Equal(TimeSpan.FromMinutes(10), r.Headers.CacheControl!.MaxAge);
    }

    [Fact]
    public async Task Pide_cada_imagen_una_sola_vez_y_con_el_recuadro_correcto()
    {
        var servidor = new Servidor();
        var c = Cliente(servidor);
        for (var i = 0; i < 2; i++) await c.GetAsync("/api/v1/mapa/terreno/movimientos_masa/10/293/546.png");
        var url = Assert.Single(servidor.Consultas);
        Assert.Contains("SERV_SUSCEPTIBLE_MOV_MASA_REGIONAL/MapServer/export?bbox=-8570731.1", url);
        Assert.Contains("layers=show:1&", url);
    }

    [Fact]
    public async Task Un_error_de_ArcGIS_con_HTTP_200_no_se_guarda_como_imagen()
    {
        var r = await Cliente(new() { Tipo = "application/json" }).GetAsync("/api/v1/mapa/terreno/movimientos_masa/10/293/546.png");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.NotEqual(true, r.Headers.CacheControl?.Public);
    }

    [Fact]
    public async Task Junta_las_paginas_de_lugares_criticos_y_omite_los_que_no_tienen_ubicacion()
    {
        var json = JsonDocument.Parse(await Cliente(new() { Tipo = "application/json" }).GetStringAsync("/api/v1/mapa/lugares-criticos"));
        Assert.Equal(["Quebrada Uno", "Quebrada Dos"], json.RootElement.EnumerateArray().Select(l => l.GetProperty("nombre").GetString()));
    }

    private sealed class Avisos(IReadOnlyList<FormaAviso>? formas) : IMapaAvisos
    {
        public Task<IReadOnlyList<FormaAviso>?> ObtenerAsync(string c, DateOnly f, Cuadro q, CancellationToken ct) => Task.FromResult(formas);
        public Task<IReadOnlyList<FormaAviso>?> MeteorologicosAsync(DateOnly f, Cuadro q, CancellationToken ct) => Task.FromResult<IReadOnlyList<FormaAviso>?>(null);
    }

    private sealed class SinCopia : ICopiaTerreno
    {
        public Task<IReadOnlyDictionary<Cuadro, CuadroGuardado>> LeerAsync(string c, IReadOnlyList<Cuadro> q, CancellationToken ct) =>
            throw new InvalidOperationException("Base de datos caída: el mapa debe seguir funcionando.");
        public Task GuardarAsync(string c, Cuadro q, CuadroGuardado g, CancellationToken ct) => throw new InvalidOperationException();
    }

    private sealed class Servidor : HttpMessageHandler
    {
        public string Tipo { get; init; } = "image/png";
        public List<string> Consultas { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            var url = r.RequestUri!.ToString();
            Consultas.Add(url);
            var json = url.Contains("resultOffset=0")
                ? """{"exceededTransferLimit":true,"features":[{"attributes":{"PARAJE":" Quebrada Uno "},"geometry":{"x":-76.7,"y":-11.9}}]}"""
                : """{"features":[{"attributes":{"PARAJE":"Quebrada Dos"},"geometry":{"x":-76.8,"y":-11.8}},{"attributes":{"PARAJE":"Sin punto"}}]}""";
            var contenido = new StringContent(json);
            contenido.Headers.ContentType = new MediaTypeHeaderValue(Tipo);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = contenido });
        }
    }
}
