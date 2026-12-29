using System.Globalization;
using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Avisos;

/// <summary>Un día de un aviso meteorológico. SENAMHI publica un mapa por cada día.</summary>
public readonly record struct ClaveMeteo(int Anio, int Numero, int Mapa)
{
    public const string Prefijo = "meteo_";

    /// <summary>Identificador con el que se guardan sus zonas.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Prefijo}{Anio}_{Numero}_{Mapa}");

    public static ClaveMeteo Leer(string texto)
    {
        var p = texto[Prefijo.Length..].Split('_').Select(int.Parse).ToArray();
        return new(p[0], p[1], p[2]);
    }
}

/// <param name="Reemplazado">Otro aviso posterior lo actualizó.</param>
public sealed record DiaMeteo(DateOnly Fecha, bool EsLluvia, bool Reemplazado);

public sealed record DiaGuardado(ClaveMeteo Clave, DateOnly Fecha, DateTimeOffset VerificadoEn);

public sealed record NivelEnFecha(DateOnly Fecha, int Nivel);

public interface IDescargaMeteorologicos
{
    /// <summary>Consulta ligera, sin el mapa. Null si ese aviso o ese día no existe.</summary>
    Task<DiaMeteo?> LeerAsync(ClaveMeteo clave, CancellationToken ct);
    Task<IReadOnlyList<ZonaDescargada>> DescargarAsync(ClaveMeteo clave, CancellationToken ct);
}

public interface IMeteorologicosRepositorio
{
    Task<IReadOnlySet<int>> ConocidosAsync(int anio, CancellationToken ct);
    Task RegistrarAsync(int anio, int numero, bool esLluvia, CancellationToken ct);
    /// <summary>Anota que se buscaron todos los avisos nuevos. No hace nada si aún no se conoce ninguno.</summary>
    Task MarcarRevisionAsync(DateTimeOffset ahora, CancellationToken ct);
    Task<DateTimeOffset?> RevisadoEnAsync(CancellationToken ct);

    Task<IReadOnlyList<DiaGuardado>> DiasAsync(DateOnly desde, CancellationToken ct);
    Task GuardarDiaAsync(ClaveMeteo clave, DateOnly fecha, IReadOnlyList<ZonaDescargada> zonas, DateTimeOffset ahora, CancellationToken ct);
    Task ConfirmarDiaAsync(ClaveMeteo clave, DateTimeOffset ahora, CancellationToken ct);
    Task EliminarDiaAsync(ClaveMeteo clave, CancellationToken ct);
    Task EliminarAnterioresAsync(DateOnly fecha, CancellationToken ct);

    /// <summary>Niveles que tocan un lugar, desde una fecha.</summary>
    Task<IReadOnlyList<NivelEnFecha>> NivelesAsync(DateOnly desde, Geometry lugar, double? precisionMetros, CancellationToken ct);
}
