using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Fuentes.Ingemmet;
using NetTopologySuite.Algorithm;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class FuenteIngemmetTests
{
    private static readonly Point Lima = new(-77.0282, -12.0432);

    private static (FuenteIngemmet, Servidor) Crear(string json, HttpStatusCode estado = HttpStatusCode.OK)
    {
        var s = new Servidor(json, estado);
        return (new FuenteIngemmet(s, TimeProvider.System, CatalogoCapas.MovimientosMasa, "capa/1",
            FuenteIngemmet.NivelesMovimientosMasa), s);
    }

    private static string Elementos(params string[] codigos) =>
        $$"""{"features":[{{string.Join(',', codigos.Select(c => $$$"""{"attributes":{"GRIDCODE":{{{c}}}}}"""))}}]}""";

    [Fact]
    public void Un_distrito_con_partes_separadas_se_envia_completo()
    {
        static Polygon Caja(double x) => new(new([new(x, 0), new(x + 1, 0), new(x + 1, 1), new(x, 1), new(x, 0)]));
        var (json, tipo) = GeometriaArcGis.Convertir(new MultiPolygon([Caja(-80), Caja(-70)]), null);
        Assert.Equal("esriGeometryPolygon", tipo);
        Assert.Equal(2, System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("rings").GetArrayLength());
    }

    [Fact]
    public async Task Devuelve_los_niveles_oficiales_del_mayor_al_menor()
    {
        var (f, s) = Crear(Elementos("2", "5", "0"));
        var r = await f.ConsultarAsync(Lima, null, default);

        Assert.Equal(EstadoDato.Ok, r.Estado);
        Assert.Equal(["Muy alta", "Baja"], r.Niveles.Select(n => n.Etiqueta));
        Assert.Null(r.FechaDato);
        Assert.Equal(HttpMethod.Post, s.Metodo);
        Assert.DoesNotContain("77.0282", s.Url);
        Assert.Equal("esriGeometryPoint", s.Campo("geometryType"));
    }

    [Theory]
    [InlineData("0", MotivoSinDato.SinClasificar)]
    [InlineData("null", MotivoSinDato.SinClasificar)]
    [InlineData(null, MotivoSinDato.NoDeterminado)]
    public async Task Sin_nivel_conocido_es_sin_dato(string? codigo, MotivoSinDato motivo)
    {
        var (f, _) = Crear(codigo is null ? Elementos() : Elementos(codigo));
        var r = await f.ConsultarAsync(Lima, null, default);
        Assert.Equal(EstadoDato.SinDato, r.Estado);
        Assert.Equal(motivo, r.Motivo);
    }

    [Fact]
    public async Task Marca_incompleta_una_respuesta_recortada()
    {
        var (f, _) = Crear("""{"features":[{"attributes":{"GRIDCODE":3}}],"exceededTransferLimit":true}""");
        Assert.False((await f.ConsultarAsync(Lima, null, default)).Completo);
    }

    [Theory]
    [InlineData("""{"error":{"code":500,"message":"not started"}}""", HttpStatusCode.OK)]
    [InlineData("{}", HttpStatusCode.OK)]
    [InlineData("<html>504</html>", HttpStatusCode.GatewayTimeout)]
    public async Task Un_error_de_la_fuente_nunca_se_confunde_con_sin_dato(string cuerpo, HttpStatusCode estado)
    {
        var (f, _) = Crear(cuerpo, estado);
        await Assert.ThrowsAsync<HttpRequestException>(() => f.ConsultarAsync(Lima, null, default));
    }

    [Fact]
    public async Task Con_GPS_impreciso_consulta_todo_el_circulo_de_error()
    {
        var (f, s) = Crear(Elementos("1"));
        await f.ConsultarAsync(Lima, 100, default);

        Assert.Equal("esriGeometryPolygon", s.Campo("geometryType"));
        var anillo = Anillo(s);
        Assert.False(Orientation.IsCCW(anillo));
        var alcance = anillo.Max(c => c.Y) - Lima.Y;
        Assert.InRange(alcance * 111_320, 100, 102);
    }

    [Fact]
    public async Task Envia_el_poligono_en_sentido_horario()
    {
        var (f, s) = Crear(Elementos("1"));
        var antihorario = new Polygon(new LinearRing([new(-77, -12), new(-76, -12), new(-76, -11), new(-77, -12)]));
        await f.ConsultarAsync(antihorario, null, default);
        Assert.False(Orientation.IsCCW(Anillo(s)));
    }

    [Fact]
    public async Task Zonas_criticas_ordena_por_cercania_y_mide_en_metros()
    {
        var s = new Servidor("""
            {"features":[
              {"attributes":{"PARAJE":"Lejos","TIPO_PELIG":"Deslizamiento","DISTRITO":"X"},"geometry":{"x":-77.0282,"y":-12.0342}},
              {"attributes":{"PARAJE":" Cerca ","TIPO_PELIG":"Flujo de detritos","DISTRITO":null},"geometry":{"x":-77.0282,"y":-12.0422}}]}
            """, HttpStatusCode.OK);
        var r = await new FuenteZonasCriticas(s, TimeProvider.System, new()).ConsultarAsync(Lima, 50, default);

        Assert.Equal(["Cerca", "Lejos"], r.Lugares.Select(l => l.Nombre));
        Assert.InRange(r.Lugares[0].DistanciaMetros, 110, 113);
        Assert.InRange(Anillo(s).Max(c => c.Y) - Lima.Y, 1050 / 111_320d, 1070 / 111_320d);
        Assert.Null(s.Campo("distance"));
    }

    [Fact]
    public async Task Zonas_criticas_de_un_poligono_usa_distancia_y_cero_si_esta_dentro()
    {
        var s = new Servidor("""{"features":[{"attributes":{"PARAJE":"Dentro"},"geometry":{"x":-76.4,"y":-11.8}}]}""", HttpStatusCode.OK);
        var area = new Polygon(new LinearRing([new(-77, -12), new(-76, -12), new(-76, -11), new(-77, -12)]));
        var r = await new FuenteZonasCriticas(s, TimeProvider.System, new()).ConsultarAsync(area, null, default);

        Assert.Equal(0, r.Lugares[0].DistanciaMetros);
        Assert.Equal("1000", s.Campo("distance"));
    }

    [Fact]
    public async Task Sin_zonas_criticas_cercanas_es_sin_cruce()
    {
        var s = new Servidor("""{"features":[]}""", HttpStatusCode.OK);
        var r = await new FuenteZonasCriticas(s, TimeProvider.System, new()).ConsultarAsync(Lima, null, default);
        Assert.Equal((EstadoDato.SinDato, MotivoSinDato.SinCruce), (r.Estado, r.Motivo!.Value));
    }

    private static Coordinate[] Anillo(Servidor s) =>
        [.. JsonDocument.Parse(s.Campo("geometry")!).RootElement.GetProperty("rings")[0].EnumerateArray()
            .Select(p => new Coordinate(p[0].GetDouble(), p[1].GetDouble()))];

    private sealed class Servidor(string cuerpo, HttpStatusCode estado) : HttpMessageHandler, IHttpClientFactory
    {
        private string _formulario = "";
        public string Url { get; private set; } = "";
        public HttpMethod? Metodo { get; private set; }

        public string? Campo(string nombre) => HttpUtility.ParseQueryString(_formulario)[nombre];
        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new("https://prueba.test/") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            (Url, Metodo) = (r.RequestUri!.ToString(), r.Method);
            _formulario = await r.Content!.ReadAsStringAsync(ct);
            return new(estado) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };
        }
    }
}
