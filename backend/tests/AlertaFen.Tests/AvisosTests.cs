using System.Net;
using System.Text;
using AlertaFen.Application.Avisos;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Fuentes.Senamhi;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class AvisosTests
{
    private static readonly Point Lugar = new(-77, -12);
    // 28 dic, 23:30 en Perú; en UTC ya es 29.
    private static readonly DateTimeOffset Ahora = new(2026, 12, 29, 4, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoy = new(2026, 12, 28);

    private static Task<ResultadoCapa> Consultar(double horasSinVerificar, params int[] niveles) =>
        Consultar(new RepositorioFalso { Aviso = new(Ahora.AddHours(-horasSinVerificar), niveles) });

    private static Task<ResultadoCapa> Consultar(RepositorioFalso r, DateTimeOffset? ahora = null) =>
        new FuenteAvisos(CatalogoCapas.Lluvia24h, r, Options.Create(new AvisosOpciones()), new Reloj(ahora)).ConsultarAsync(Lugar, null, default);

    [Fact]
    public async Task Muestra_primero_el_nivel_mas_grave_y_usa_la_fecha_de_Peru()
    {
        var r = await Consultar(1, 2, 4, 1);
        Assert.Equal(EstadoDato.Ok, r.Estado);
        Assert.Equal([4, 2], r.Niveles.Select(n => n.Codigo));
        Assert.Equal(Hoy, r.FechaDato);
    }

    [Fact]
    public async Task Sin_copia_de_hoy_no_afirma_que_no_haya_aviso() =>
        Assert.Equal(EstadoDato.NoDisponible, (await Consultar(new RepositorioFalso())).Estado);

    [Fact]
    public async Task Nivel_1_o_ninguna_zona_es_sin_aviso()
    {
        Assert.Equal(MotivoSinDato.SinCruce, (await Consultar(1, 1)).Motivo);
        Assert.Equal(MotivoSinDato.SinCruce, (await Consultar(1)).Motivo);
    }

    [Fact]
    public async Task Un_nivel_desconocido_no_se_trata_como_sin_aviso() =>
        Assert.Equal(MotivoSinDato.SinClasificar, (await Consultar(1, 7)).Motivo);

    [Fact]
    public async Task Copia_antigua_conserva_el_aviso_pero_no_afirma_su_ausencia()
    {
        Assert.Equal(EstadoDato.Desactualizado, (await Consultar(8, 3)).Estado);
        Assert.Equal(EstadoDato.NoDisponible, (await Consultar(8)).Estado);
    }

    [Theory]
    [InlineData(null, "2026-12-28", 1)]   // Falta y ya se publicó.
    [InlineData(null, "2026-12-27", 1)]   // La fuente sigue en ayer: es el último.
    [InlineData(null, null, 0)]           // Capa vacía.
    [InlineData(1d, "2026-12-28", 0)]     // Descargada hace poco.
    [InlineData(4d, "2026-12-28", 1)]     // Toca refrescar.
    public async Task Descarga_solo_cuando_hace_falta(double? horas, string? publicada, int guardados)
    {
        var repo = new RepositorioFalso { Aviso = horas is { } h ? new(Ahora.AddHours(-h), []) : null };
        await Ingesta(repo, new DescargaFalsa(publicada)).EjecutarAsync(default);
        Assert.Equal(guardados, repo.Guardados);
    }

    [Fact]
    public async Task Si_una_capa_falla_la_otra_se_actualiza()
    {
        var repo = new RepositorioFalso();
        await Ingesta(repo, new DescargaFalsa("fecha rota"), new DescargaFalsa("2026-12-28")).EjecutarAsync(default);
        Assert.Equal(1, repo.Guardados);
    }

    private static DateTimeOffset Dia29(int hora, int minuto = 0) => new(2026, 12, 29, hora, minuto, 0, TimeSpan.FromHours(-5));

    [Theory]
    [InlineData("lluvia_24h", 29, 10, 59, false)]
    [InlineData("lluvia_24h", 29, 11, 0, true)]
    [InlineData("activacion_quebradas", 29, 11, 59, false)]
    [InlineData("activacion_quebradas", 29, 12, 0, true)]
    [InlineData("lluvia_24h", 30, 10, 59, true)]
    [InlineData("lluvia_24h", 30, 11, 0, null)] // Un día después de vencer ya no se usa.
    public async Task Usa_el_ultimo_aviso_hasta_que_salga_el_siguiente(string capa, int dia, int hora, int minuto, bool? vencido)
    {
        var ahora = Dia29(hora, minuto).AddDays(dia - 29);
        foreach (int[] niveles in new int[][] { [3], [] })
        {
            var repo = new RepositorioFalso { Aviso = new(ahora.AddHours(-1), niveles) };
            var r = await new FuenteAvisos(CatalogoCapas.Todas.Single(c => c.Id == capa), repo,
                Options.Create(new AvisosOpciones()), new Reloj(ahora)).ConsultarAsync(Lugar, null, default);
            Assert.Equal(vencido is null ? EstadoDato.NoDisponible : niveles.Length > 0 ? EstadoDato.Ok : EstadoDato.SinDato, r.Estado);
            Assert.Equal(vencido ?? false, r.Vencido);
            Assert.Equal(vencido is null ? null : Dia29(capa == "lluvia_24h" ? 11 : 12), r.VigenteHasta);
        }
    }

    [Theory]
    [InlineData(8, null, "2026-12-28", 1)]  // Aún rige y no hay copia.
    [InlineData(8, 1d, "2026-12-28", 0)]    // Aún rige y ya está guardado.
    [InlineData(8, 4d, "2026-12-28", 1)]    // Aún rige y toca refrescar.
    [InlineData(8, 1d, "2026-12-29", 1)]    // Salió uno nuevo: no se espera a que venza el anterior.
    [InlineData(15, null, "2026-12-28", 1)] // Venció, pero es el último.
    [InlineData(15, 1d, "2026-12-28", 0)]
    [InlineData(15, null, "2026-12-27", 0)] // Demasiado antiguo.
    [InlineData(8, 4d, "2026-12-27", 0)]    // La fuente retrocedió.
    public async Task Conserva_el_ultimo_aviso(int hora, double? horas, string publicada, int guardados)
    {
        var ahora = Dia29(hora);
        var repo = new RepositorioFalso { Aviso = horas is { } h ? new(ahora.AddHours(-h), []) : null };
        await Ingesta(repo, ahora, new DescargaFalsa(publicada)).EjecutarAsync(default);
        Assert.Equal(guardados, repo.Guardados);
        if (guardados > 0) Assert.True(repo.Desde <= Hoy); // No borra el aviso en uso.
    }

    private const string Zona = """{"type":"Feature","geometry":{"type":"Polygon","coordinates":[[[-77,-12],[-76,-12],[-76,-11],[-77,-12]]]},"properties":{"nivel":"Nivel 3","fecha":"2026-12-28Z"}}""";

    [Fact]
    public async Task Lee_el_formato_de_SENAMHI()
    {
        var z = Assert.Single(await Descargar($$"""{"type":"FeatureCollection","totalFeatures":1,"features":[{{Zona}}]}"""));
        Assert.Equal((Hoy, 3, 4326), (z.Fecha, z.Nivel, z.Geometria.SRID));
    }

    [Theory]
    [InlineData("""{"totalFeatures":0,"features":[]}""")]
    [InlineData("""{"totalFeatures":5,"features":[ZONA]}""")]
    [InlineData("<ServiceExceptionReport/>")]
    public async Task Rechaza_respuestas_vacias_recortadas_o_con_error(string cuerpo) =>
        await Assert.ThrowsAnyAsync<Exception>(() => Descargar(cuerpo.Replace("ZONA", Zona)));

    private static Task<IReadOnlyList<ZonaDescargada>> Descargar(string cuerpo) =>
        new DescargaAvisosSenamhi(new Servidor(cuerpo), "lluvia_24h", "a:b").DescargarAsync(default);

    private static IngestaAvisos Ingesta(RepositorioFalso repo, params IDescargaAvisos[] d) => Ingesta(repo, null, d);

    private static IngestaAvisos Ingesta(RepositorioFalso repo, DateTimeOffset? ahora, params IDescargaAvisos[] d) =>
        new(d, repo, Options.Create(new AvisosOpciones()), new Reloj(ahora), NullLogger<IngestaAvisos>.Instance);

    private sealed class Reloj(DateTimeOffset? ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora ?? Ahora;
    }

    private sealed class DescargaFalsa(string? publicada) : IDescargaAvisos
    {
        public string CapaId => "lluvia_24h";
        public async Task<DateOnly?> FechaPublicadaAsync(CancellationToken ct)
        {
            await Task.Yield();
            return publicada is null ? null : DateOnly.Parse(publicada);
        }
        public Task<IReadOnlyList<ZonaDescargada>> DescargarAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ZonaDescargada>>([new(Hoy, 3, Lugar)]);
    }

    private sealed class RepositorioFalso : IAvisosRepositorio
    {
        public AvisoEnLugar? Aviso { get; init; }
        public int Guardados { get; private set; }
        public DateOnly? Desde { get; private set; }
        // Solo hay copia del 28 de diciembre.
        private AvisoEnLugar? Para(DateOnly f) => f == Hoy ? Aviso : null;
        public Task<AvisoEnLugar?> ObtenerAsync(string c, DateOnly f, Geometry g, double? p, CancellationToken ct) => Task.FromResult(Para(f));
        public Task<DateTimeOffset?> VerificadoEnAsync(string c, DateOnly f, CancellationToken ct) => Task.FromResult(Para(f)?.VerificadoEn);
        public Task GuardarAsync(string c, IReadOnlyList<ZonaDescargada> z, DateOnly h, DateTimeOffset a, CancellationToken ct)
        {
            Guardados++;
            Desde = h;
            return Task.CompletedTask;
        }
    }

    private sealed class Servidor(string cuerpo) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new("https://prueba.test/") };
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") });
    }
}
