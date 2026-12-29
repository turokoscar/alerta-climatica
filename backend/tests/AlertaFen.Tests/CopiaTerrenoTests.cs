using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using AlertaFen.Application.Abstracciones;
using AlertaFen.Application.Mapa;
using AlertaFen.Domain.Capas;
using AlertaFen.Infrastructure.Fuentes.Ingemmet;
using Microsoft.Extensions.Logging.Abstractions;
using NetTopologySuite.Geometries;

namespace AlertaFen.Tests;

public sealed class CopiaTerrenoTests
{
    private static readonly (byte, byte, byte, byte) Media = (255, 255, 0, 204), Alta = (255, 153, 0, 204), Nada = (0, 0, 0, 0);
    private static readonly Point Chosica = new(-76.6978, -11.9365);
    private static readonly Cuadro CuadroChosica = Assert.Single(new LectorCuadros(Chosica, null).Cuadros);

    [Fact]
    public void Ubica_el_cuadro_del_mapa_y_agrega_los_vecinos_que_toca_el_margen_del_GPS()
    {
        Assert.Equal(new Cuadro(13, 2350, 4369), CuadroChosica);
        Assert.True(new LectorCuadros(Chosica, 5000).Cuadros.Count >= 4);
    }

    [Fact]
    public async Task Si_INGEMMET_falla_responde_con_la_copia_y_su_fecha()
    {
        var r = await Fuente(new Copia(Imagen((_, _) => Alta))).ConsultarAsync(Chosica, null, default);
        Assert.Equal(EstadoDato.Desactualizado, r.Estado);
        Assert.Equal("Alta", Assert.Single(r.Niveles).Etiqueta);
        Assert.Equal(Copia.Dia, DateOnly.FromDateTime(r.ObtenidoEn!.Value.DateTime));
    }

    [Fact]
    public async Task Un_punto_toma_solo_su_pixel_y_una_zona_todos_los_suyos()
    {
        // Mitad izquierda media y mitad derecha alta.
        var copia = new Copia(Imagen((x, _) => x < 128 ? Media : Alta));
        var zona = (Polygon)new GeometryFactory().ToGeometry(Limites(CuadroChosica));
        zona = (Polygon)zona.Buffer(-0.005);
        Assert.Equal(["Alta", "Media"], (await Fuente(copia).ConsultarAsync(zona, null, default)).Niveles.Select(n => n.Etiqueta));

        var borde = Limites(CuadroChosica);
        var izquierda = new Point(borde.MinX + borde.Width / 4, borde.Centre.Y);
        Assert.Equal(["Media"], (await Fuente(copia).ConsultarAsync(izquierda, null, default)).Niveles.Select(n => n.Etiqueta));
    }

    [Fact]
    public async Task Una_copia_sin_color_no_afirma_que_no_haya_peligro()
    {
        var r = await Fuente(new Copia(Imagen((_, _) => Nada))).ConsultarAsync(Chosica, null, default);
        Assert.Equal((EstadoDato.SinDato, MotivoSinDato.NoDeterminado), (r.Estado, r.Motivo!.Value));
    }

    [Fact]
    public async Task Sin_todos_los_cuadros_o_con_una_imagen_danada_la_consulta_falla()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => Fuente(new Copia(null)).ConsultarAsync(Chosica, null, default));
        await Assert.ThrowsAsync<InvalidDataException>(() => Fuente(new Copia([1, 2, 3])).ConsultarAsync(Chosica, null, default));
    }

    [Fact]
    public async Task Si_la_persona_cancela_no_se_usa_la_copia()
    {
        using var cancelado = new CancellationTokenSource();
        cancelado.Cancel();
        await Assert.ThrowsAnyAsync<Exception>(() => Fuente(new Copia(Imagen((_, _) => Alta))).ConsultarAsync(Chosica, null, cancelado.Token));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(1, false)]
    [InlineData(31, true)]
    public async Task Tras_una_consulta_correcta_pide_solo_los_cuadros_que_faltan_o_vencieron(int? diasDeAntiguedad, bool pide)
    {
        var cola = new ColaTerreno();
        var copia = new Copia(diasDeAntiguedad is null ? null : [1]) { Obtenido = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5)).AddDays(-(diasDeAntiguedad ?? 0)) };
        await Fuente(copia, cola, falla: false).ConsultarAsync(Chosica, null, default);

        await using var pedidos = cola.LeerAsync(default).GetAsyncEnumerator();
        var siguiente = pedidos.MoveNextAsync();
        Assert.Equal(pide, siguiente.IsCompletedSuccessfully);
        if (pide) Assert.Equal((CatalogoCapas.MovimientosMasa.Id, CuadroChosica), pedidos.Current);
        else cola.Pedir("fin", default); // Libera la espera antes de cerrar.
        await siguiente;
    }

    [Theory]
    [InlineData(5, false)]  // Copia reciente: no se molesta a INGEMMET.
    [InlineData(40, true)]  // Vencida: se pide y, como falla, se usa igual.
    public async Task El_mapa_se_pinta_con_la_copia(int dias, bool consulta)
    {
        byte[] imagen = Imagen((_, _) => Media);
        var servidor = new ServidorCaido();
        using var mapa = new MapaIngemmet(servidor, new(), new Copia(imagen) { Obtenido = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5)).AddDays(-dias) },
            TimeProvider.System, NullLogger<MapaIngemmet>.Instance);
        Assert.Equal(imagen, await mapa.ImagenAsync(CatalogoCapas.MovimientosMasa.Id, CuadroChosica, default));
        Assert.Equal(consulta, servidor.Consultas > 0);
    }

    [Fact]
    public void Lee_todos_los_filtros_del_formato_PNG()
    {
        (byte, byte, byte, byte) Color(int x, int y) => ((byte)(x * 7), (byte)(y * 13), (byte)(x ^ y), (byte)(x + y));
        var imagen = new ImagenPng(Imagen(Color), 256);
        for (var y = 0; y < 256; y++)
            for (var x = 0; x < 256; x++) Assert.Equal(Color(x, y), imagen[x, y]);
    }

    private static FuenteConCopia Fuente(ICopiaTerreno copia, ColaTerreno? cola = null, bool falla = true) => new(
        new EnLinea(falla), CatalogoCapas.MovimientosMasa, FuenteIngemmet.NivelesMovimientosMasa, FuenteConCopia.ColoresMovimientosMasa,
        copia, cola ?? new(), TimeProvider.System, NullLogger<FuenteConCopia>.Instance);

    private static Envelope Limites(Cuadro c)
    {
        double n = 1 << c.Z;
        double Lat(int y) => Math.Atan(Math.Sinh(Math.PI * (1 - 2 * y / n))) * 180 / Math.PI;
        return new(c.X / n * 360 - 180, (c.X + 1) / n * 360 - 180, Lat(c.Y), Lat(c.Y + 1));
    }

    /// <summary>Crea un PNG que usa en cada fila un filtro distinto.</summary>
    private static byte[] Imagen(Func<int, int, (byte R, byte G, byte B, byte A)> color)
    {
        const int lado = 256, fila = lado * 4;
        var p = new byte[lado, fila];
        for (var y = 0; y < lado; y++)
            for (var x = 0; x < lado; x++)
                (p[y, x * 4], p[y, x * 4 + 1], p[y, x * 4 + 2], p[y, x * 4 + 3]) = color(x, y);

        using var datos = new MemoryStream();
        using (var z = new ZLibStream(datos, CompressionLevel.Fastest, leaveOpen: true))
            for (var y = 0; y < lado; y++)
            {
                z.WriteByte((byte)(y % 5));
                for (var i = 0; i < fila; i++)
                {
                    int a = i >= 4 ? p[y, i - 4] : 0, b = y > 0 ? p[y - 1, i] : 0, c = i >= 4 && y > 0 ? p[y - 1, i - 4] : 0;
                    var t = a + b - c;
                    var paeth = new[] { a, b, c }.MinBy(v => Math.Abs(t - v));
                    z.WriteByte((byte)(p[y, i] - (y % 5) switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) / 2, _ => paeth }));
                }
            }

        using var png = new MemoryStream();
        png.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        Bloque("IHDR"u8, [0, 0, 1, 0, 0, 0, 1, 0, 8, 6, 0, 0, 0]);
        Bloque("IDAT"u8, datos.ToArray());
        Bloque("IEND"u8, []);
        return png.ToArray();

        void Bloque(ReadOnlySpan<byte> tipo, ReadOnlySpan<byte> contenido)
        {
            Span<byte> largo = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(largo, contenido.Length);
            png.Write(largo);
            png.Write(tipo);
            png.Write(contenido);
            png.Write([0, 0, 0, 0]); // El lector no comprueba el CRC.
        }
    }

    private sealed class Copia(byte[]? imagen) : ICopiaTerreno
    {
        public static readonly DateOnly Dia = new(2026, 12, 20);
        public DateOnly Obtenido { get; init; } = Dia;

        public Task<IReadOnlyDictionary<Cuadro, CuadroGuardado>> LeerAsync(string capaId, IReadOnlyList<Cuadro> cuadros, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Cuadro, CuadroGuardado>>(
                imagen is null ? new() : cuadros.ToDictionary(c => c, _ => new CuadroGuardado(imagen, Obtenido)));

        public Task GuardarAsync(string capaId, Cuadro cuadro, CuadroGuardado copia, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class EnLinea(bool falla) : IFuenteCapa
    {
        public string CapaId => CatalogoCapas.MovimientosMasa.Id;
        public Task<ResultadoCapa> ConsultarAsync(Geometry g, double? p, CancellationToken ct) => falla
            ? throw new HttpRequestException("ArcGIS respondió con el error 499.")
            : Task.FromResult(ResultadoCapa.SinDato(CatalogoCapas.MovimientosMasa, MotivoSinDato.NoDeterminado, DateTimeOffset.UtcNow));
    }

    private sealed class ServidorCaido : HttpMessageHandler, IHttpClientFactory
    {
        public int Consultas { get; private set; }
        public HttpClient CreateClient(string name) => new(this, false);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Consultas++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
        }
    }
}
