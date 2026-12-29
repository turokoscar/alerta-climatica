using System.Net;
using System.Text;
using AlertaFen.Application.Avisos;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Fuentes.Senamhi;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class MeteorologicosTests
{
    private static readonly Point Lugar = new(-77, -12);
    private static readonly DateTimeOffset Ahora = new(2026, 12, 29, 20, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoy = new(2026, 12, 29);

    // ---- Consulta ----

    private static async Task<ResultadoCapa> Consultar(int[]? diario, double? horasRevision, params (int Dia, int Nivel)[] meteo)
    {
        var opciones = Options.Create(new AvisosOpciones());
        var reloj = new Reloj(Ahora);
        var repo = new Repo { Revisado = horasRevision is { } h ? Ahora.AddHours(-h) : null };
        repo.Niveles.AddRange(meteo.Select(m => new NivelEnFecha(Hoy.AddDays(m.Dia), m.Nivel)));
        return await new FuenteLluvia(new(CatalogoCapas.Lluvia24h, new Diario(diario), opciones, reloj), repo, opciones, reloj,
            NullLogger<FuenteLluvia>.Instance).ConsultarAsync(Lugar, null, default);
    }

    [Fact]
    public async Task Rige_el_nivel_mas_alto_de_los_dos_avisos()
    {
        var r = await Consultar([2], 1, (0, 4));
        Assert.Equal([4, 2], r.Niveles.Select(n => n.Codigo));
        Assert.Equal(Hoy, r.FechaDato);

        r = await Consultar([4], 1, (0, 3));
        Assert.Equal([4, 3], r.Niveles.Select(n => n.Codigo));
        Assert.Equal(Hoy.AddDays(-1), r.FechaDato); // Manda el diario, que es de ayer.
    }

    [Fact]
    public async Task Un_aviso_futuro_no_se_muestra_como_de_hoy()
    {
        var r = await Consultar([], 1, (1, 2), (1, 4), (2, 3), (3, 1));
        Assert.Equal(EstadoDato.SinDato, r.Estado);
        Assert.Equal([new(Hoy.AddDays(1), 4), new(Hoy.AddDays(2), 3)], r.Proximos);
    }

    [Theory]
    [InlineData(1d, 1, EstadoDato.SinDato)]
    [InlineData(8d, 1, EstadoDato.NoDisponible)]   // Pudo salir uno nuevo.
    [InlineData(null, 1, EstadoDato.NoDisponible)] // Nunca se revisó.
    [InlineData(1d, 0, EstadoDato.NoDisponible)]   // Nivel no reconocido.
    public async Task Sin_el_diario_solo_descarta_el_aviso_si_la_revision_es_reciente(double? horas, int nivel, EstadoDato esperado) =>
        Assert.Equal(esperado, (await Consultar(null, horas, (0, nivel))).Estado);

    // ---- Ingesta ----

    private static Task Ingerir(Repo repo, Fuente fuente, DateTimeOffset? ahora = null) =>
        new IngestaMeteorologicos(fuente, repo, Options.Create(new AvisosOpciones()), new Reloj(ahora ?? Ahora),
            NullLogger<IngestaMeteorologicos>.Instance).EjecutarAsync(default);

    [Fact]
    public async Task Guarda_los_dias_vigentes_de_lluvia_y_recuerda_los_demas()
    {
        var fuente = new Fuente();
        fuente.Agregar(535, lluvia: false, 28, 29);
        fuente.Agregar(536, lluvia: true, 28, 29, 30);
        fuente.Agregar(538, lluvia: true, 30); // Falta el 537.
        var repo = new Repo();
        await Ingerir(repo, fuente);

        Assert.Equal(["meteo_2026_536_2", "meteo_2026_536_3", "meteo_2026_538_1"], repo.Dias.Keys.Select(k => k.ToString()).Order());
        Assert.Equal([535, 536, 538], repo.Conocidos.Order());
        Assert.Equal(Ahora, repo.Revisado);

        fuente.Agregar(537, lluvia: true, 29); // Publicado en desorden.
        await Ingerir(repo, fuente);
        Assert.Contains(new(2026, 537, 1), repo.Dias.Keys);
    }

    [Fact]
    public async Task Retira_los_dias_que_otro_aviso_reemplaza()
    {
        var fuente = new Fuente();
        fuente.Agregar(535, lluvia: true, 29, 30);
        var repo = new Repo();
        await Ingerir(repo, fuente);
        fuente.Reemplazar(535, 2);
        fuente.Agregar(536, lluvia: true, 30);
        await Ingerir(repo, fuente);
        Assert.Equal(["meteo_2026_535_1", "meteo_2026_536_1"], repo.Dias.Keys.Select(k => k.ToString()).Order());
    }

    [Fact]
    public async Task Si_uno_falla_se_reintenta_y_no_se_da_por_revisado()
    {
        var fuente = new Fuente { Falla = 535 };
        fuente.Agregar(535, lluvia: true, 29);
        fuente.Agregar(536, lluvia: true, 29);
        var repo = new Repo();
        await Ingerir(repo, fuente);
        Assert.Equal([536], repo.Conocidos);
        Assert.Null(repo.Revisado);

        fuente.Falla = 0;
        await Ingerir(repo, fuente);
        Assert.Equal([535, 536], repo.Conocidos.Order());
        Assert.NotNull(repo.Revisado);
    }

    [Fact]
    public async Task En_enero_empieza_por_el_numero_1()
    {
        var fuente = new Fuente { Anio = 2027 };
        fuente.Agregar(1, lluvia: false, 29);
        var repo = new Repo();
        await Ingerir(repo, fuente, new(2027, 1, 10, 15, 0, 0, TimeSpan.Zero));
        Assert.Equal([1], repo.Conocidos);
        Assert.All(fuente.Pedidos, c => Assert.Equal(2027, c.Anio));
    }

    // ---- Formato de SENAMHI ----

    [Theory]
    [InlineData("1", 3, true, false)]
    [InlineData("2", 3, true, false)]
    [InlineData("10", 3, false, false)]
    [InlineData("1", 5, true, true)]
    public async Task Lee_el_dia_el_tipo_y_si_fue_reemplazado(string codigo, int pub, bool lluvia, bool reemplazado)
    {
        var servidor = new Servidor($$$"""{"totalFeatures":1,"features":[{"type":"Feature","geometry":null,"properties":{"nivel":"Nivel 4","cod_fen":"{{{codigo}}}","fech_ini":"2026-12-30T05:00:00Z","pub":{{{pub}}}}}]}""");
        var d = await new DescargaMeteorologicosSenamhi(servidor).LeerAsync(new(2026, 544, 1), default);
        Assert.Equal(new DiaMeteo(new(2026, 12, 30), lluvia, reemplazado), d);
        Assert.EndsWith("viewparams=qry:544_1_2026", servidor.Url);
    }

    [Fact]
    public async Task Un_numero_sin_publicar_no_es_un_error() =>
        Assert.Null(await new DescargaMeteorologicosSenamhi(new Servidor("""{"totalFeatures":0,"features":[]}""")).LeerAsync(new(2026, 545, 1), default));

    private sealed class Reloj(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    /// <summary>Aviso de 24 horas de ayer, todavía el último publicado.</summary>
    private sealed class Diario(int[]? niveles) : IAvisosRepositorio
    {
        public Task<AvisoEnLugar?> ObtenerAsync(string c, DateOnly f, Geometry g, double? p, CancellationToken ct) =>
            Task.FromResult(niveles is not null && f == Hoy.AddDays(-1) ? new AvisoEnLugar(Ahora.AddHours(-1), niveles) : null);
        public Task<DateTimeOffset?> VerificadoEnAsync(string c, DateOnly f, CancellationToken ct) => throw new NotSupportedException();
        public Task GuardarAsync(string c, IReadOnlyList<ZonaDescargada> z, DateOnly d, DateTimeOffset a, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Fuente : IDescargaMeteorologicos
    {
        private readonly Dictionary<ClaveMeteo, DiaMeteo> _dias = [];
        public int Anio { get; init; } = 2026;
        public int Falla { get; set; }
        public List<ClaveMeteo> Pedidos { get; } = [];

        public void Agregar(int numero, bool lluvia, params int[] dias)
        {
            for (var i = 0; i < dias.Length; i++) _dias[new(Anio, numero, i + 1)] = new(new(2026, 12, dias[i]), lluvia, false);
        }

        public void Reemplazar(int numero, int mapa) =>
            _dias[new(Anio, numero, mapa)] = _dias[new(Anio, numero, mapa)] with { Reemplazado = true };

        public Task<DiaMeteo?> LeerAsync(ClaveMeteo c, CancellationToken ct)
        {
            Pedidos.Add(c);
            return c.Numero == Falla ? throw new HttpRequestException() : Task.FromResult(_dias.GetValueOrDefault(c));
        }

        public Task<IReadOnlyList<ZonaDescargada>> DescargarAsync(ClaveMeteo c, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ZonaDescargada>>([new(_dias[c].Fecha, 3, Lugar)]);
    }

    private sealed class Repo : IMeteorologicosRepositorio
    {
        public HashSet<int> Conocidos { get; } = [];
        public Dictionary<ClaveMeteo, DiaGuardado> Dias { get; } = [];
        public List<NivelEnFecha> Niveles { get; } = [];
        public DateTimeOffset? Revisado { get; set; }

        public Task<IReadOnlySet<int>> ConocidosAsync(int anio, CancellationToken ct) => Task.FromResult<IReadOnlySet<int>>(Conocidos.ToHashSet());
        public Task RegistrarAsync(int anio, int numero, bool l, CancellationToken ct) => Hecho(() => Conocidos.Add(numero));
        public Task MarcarRevisionAsync(DateTimeOffset a, CancellationToken ct) => Hecho(() => Revisado = a);
        public Task<DateTimeOffset?> RevisadoEnAsync(CancellationToken ct) => Task.FromResult(Revisado);
        public Task<IReadOnlyList<DiaGuardado>> DiasAsync(DateOnly desde, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DiaGuardado>>([.. Dias.Values.Where(d => d.Fecha >= desde)]);
        public Task GuardarDiaAsync(ClaveMeteo c, DateOnly f, IReadOnlyList<ZonaDescargada> z, DateTimeOffset a, CancellationToken ct) =>
            Hecho(() => Dias[c] = new(c, f, a));
        public Task ConfirmarDiaAsync(ClaveMeteo c, DateTimeOffset a, CancellationToken ct) => Hecho(() => Dias[c] = Dias[c] with { VerificadoEn = a });
        public Task EliminarDiaAsync(ClaveMeteo c, CancellationToken ct) => Hecho(() => Dias.Remove(c));
        public Task EliminarAnterioresAsync(DateOnly f, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<NivelEnFecha>> NivelesAsync(DateOnly d, Geometry g, double? p, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<NivelEnFecha>>(Niveles);

        private static Task Hecho(Action accion)
        {
            accion();
            return Task.CompletedTask;
        }
    }

    private sealed class Servidor(string cuerpo) : HttpMessageHandler, IHttpClientFactory
    {
        public string Url { get; private set; } = "";
        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new("https://prueba.test/") };
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Url = r.RequestUri!.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") });
        }
    }
}
