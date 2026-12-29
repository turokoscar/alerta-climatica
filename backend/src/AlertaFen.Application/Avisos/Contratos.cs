using NetTopologySuite.Geometries;

namespace AlertaFen.Application.Avisos;

public sealed record ZonaDescargada(DateOnly Fecha, int Nivel, Geometry Geometria);

/// <summary>Niveles del aviso de un día que tocan un lugar, y cuándo se comprobó la copia.</summary>
public sealed record AvisoEnLugar(DateTimeOffset VerificadoEn, IReadOnlyList<int> Niveles);

public interface IAvisosRepositorio
{
    /// <summary>Devuelve null si no hay copia del aviso de esa fecha.</summary>
    Task<AvisoEnLugar?> ObtenerAsync(string capaId, DateOnly fecha, Geometry lugar, double? precisionMetros, CancellationToken ct);

    Task<DateTimeOffset?> VerificadoEnAsync(string capaId, DateOnly fecha, CancellationToken ct);

    /// <summary>Reemplaza en una transacción los días descargados y borra los anteriores a <paramref name="desde"/>.</summary>
    Task GuardarAsync(string capaId, IReadOnlyList<ZonaDescargada> zonas, DateOnly desde, DateTimeOffset ahora, CancellationToken ct);
}

public interface IDescargaAvisos
{
    string CapaId { get; }

    /// <summary>Consulta ligera: fecha del aviso publicado, sin descargarlo.</summary>
    Task<DateOnly?> FechaPublicadaAsync(CancellationToken ct);

    Task<IReadOnlyList<ZonaDescargada>> DescargarAsync(CancellationToken ct);
}

public static class HoraPeru
{
    // El Perú no usa horario de verano.
    internal static readonly TimeSpan Desfase = TimeSpan.FromHours(-5);

    public static DateOnly Hoy(this TimeProvider reloj) =>
        Dia(reloj.GetUtcNow());

    public static DateOnly Dia(DateTimeOffset momento) => DateOnly.FromDateTime(momento.ToOffset(Desfase).DateTime);
}
