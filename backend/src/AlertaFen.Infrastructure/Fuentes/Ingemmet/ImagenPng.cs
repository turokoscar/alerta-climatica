using System.Buffers.Binary;
using System.IO.Compression;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

/// <summary>Lee los PNG que entrega INGEMMET (RGBA de 8 bits, sin entrelazar). Rechaza cualquier otro formato.</summary>
public sealed class ImagenPng
{
    private const int Canales = 4;
    private readonly byte[] _pixeles;

    public int Lado { get; }

    public ImagenPng(ReadOnlySpan<byte> png, int lado)
    {
        ReadOnlySpan<byte> firma = [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10];
        if (!png.StartsWith(firma)) throw new InvalidDataException("No es un PNG.");

        using var comprimido = new MemoryStream();
        for (var i = firma.Length; i + 12 <= png.Length;)
        {
            var largo = BinaryPrimitives.ReadInt32BigEndian(png[i..]);
            if (largo < 0 || largo > png.Length - i - 12) throw new InvalidDataException("PNG recortado.");
            var tipo = png.Slice(i + 4, 4);
            var datos = png.Slice(i + 8, largo);
            if (tipo.SequenceEqual("IHDR"u8))
            {
                var correcto = largo == 13 && BinaryPrimitives.ReadInt32BigEndian(datos) == lado
                    && BinaryPrimitives.ReadInt32BigEndian(datos[4..]) == lado && datos[8..].SequenceEqual((ReadOnlySpan<byte>)[8, 6, 0, 0, 0]);
                if (!correcto) throw new InvalidDataException("Formato de PNG no admitido.");
                Lado = lado;
            }
            else if (tipo.SequenceEqual("IDAT"u8)) comprimido.Write(datos);
            i += largo + 12;
        }
        if (Lado == 0) throw new InvalidDataException("PNG sin cabecera.");

        comprimido.Position = 0;
        using var zlib = new ZLibStream(comprimido, CompressionMode.Decompress);
        var fila = lado * Canales;
        _pixeles = new byte[fila * lado];
        for (var y = 0; y < lado; y++)
        {
            var filtro = zlib.ReadByte();
            zlib.ReadExactly(_pixeles, y * fila, fila);
            QuitarFiltro(filtro, y * fila, fila);
        }
    }

    public (byte R, byte G, byte B, byte A) this[int x, int y]
    {
        get
        {
            var i = (y * Lado + x) * Canales;
            return (_pixeles[i], _pixeles[i + 1], _pixeles[i + 2], _pixeles[i + 3]);
        }
    }

    // Cada fila llega como diferencia con los píxeles vecinos (PNG, sección 9).
    private void QuitarFiltro(int filtro, int inicio, int fila)
    {
        for (var n = 0; n < fila; n++)
        {
            var i = inicio + n;
            int a = n >= Canales ? _pixeles[i - Canales] : 0;
            int b = inicio > 0 ? _pixeles[i - fila] : 0;
            int c = n >= Canales && inicio > 0 ? _pixeles[i - fila - Canales] : 0;
            _pixeles[i] += filtro switch
            {
                0 => 0,
                1 => (byte)a,
                2 => (byte)b,
                3 => (byte)((a + b) / 2),
                4 => (byte)Paeth(a, b, c),
                _ => throw new InvalidDataException("Filtro de PNG desconocido.")
            };
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        var (pa, pb, pc) = (Math.Abs(b - c), Math.Abs(a - c), Math.Abs(a + b - 2 * c));
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
