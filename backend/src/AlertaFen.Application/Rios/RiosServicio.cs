using AlertaFen.Application.Consultas;
using AlertaFen.Application.Errores;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;

namespace AlertaFen.Application.Rios;

public sealed record RiosRespuesta(int RadioKm, DateTimeOffset ObtenidoEn, IReadOnlyList<RioCercano> Avisos);

/// <param name="Poblado">El más cercano de los que podrían afectarse; null si ninguno está dentro del radio.</param>
public sealed record RioCercano(
    string Rio, int Nivel, DateTimeOffset Fin, DateTimeOffset? MedidoEn, SitioCercano Estacion, SitioCercano? Poblado);

public sealed record SitioCercano(string Nombre, int DistanciaMetros);

public interface IRiosServicio
{
    Task<RiosRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct);
}

/// <summary>Avisos de río vigentes cuya estación o cuyos poblados están cerca del lugar. Todo se calcula aquí: el lugar no se envía a SENAMHI.</summary>
public sealed class RiosServicio(ValidadorLugar validador, ICopiaRios copia, TimeProvider reloj) : IRiosServicio
{
    private const int RadioKm = 20;
    private const double MetrosPorGrado = 111_320;
    private static readonly TimeSpan MaximaAntiguedad = TimeSpan.FromHours(2);

    public async Task<RiosRespuesta> ConsultarAsync(ConsultaPeticion peticion, CancellationToken ct)
    {
        var lugar = await validador.ValidarAsync(peticion, ct);
        var ahora = reloj.GetUtcNow();
        // Con una lista antigua podría faltar un aviso nuevo: es mejor decir que no se pudo consultar.
        if (copia.Actual is not { } c || ahora - c.ObtenidoEn > MaximaAntiguedad)
            throw new FuenteNoDisponibleException("No pudimos consultar los avisos de ríos.");

        // Plano local en metros: a esta distancia el error es mínimo.
        var cos = Math.Cos(lugar.Centroid.Y * Math.PI / 180);
        var plano = new AffineTransformation(MetrosPorGrado * cos, 0, 0, 0, MetrosPorGrado, 0);
        var aqui = plano.Transform(lugar);
        var radio = RadioKm * 1000 + (peticion.PrecisionMetros ?? 0);

        SitioCercano Medir(Sitio s) =>
            new(s.Nombre, (int)aqui.Distance(plano.Transform(new Point(s.Longitud, s.Latitud))));

        var cercanos =
            from a in c.Avisos
            where a.Inicio <= ahora && ahora < a.Fin
            let estacion = Medir(a.Estacion)
            let poblado = a.Poblados.Select(Medir).Where(p => p.DistanciaMetros <= radio).MinBy(p => p.DistanciaMetros)
            where poblado is not null || estacion.DistanciaMetros <= radio
            orderby a.Nivel descending, Math.Min(estacion.DistanciaMetros, poblado?.DistanciaMetros ?? int.MaxValue)
            select new RioCercano(a.Rio, a.Nivel, a.Fin, a.MedidoEn, estacion, poblado);
        return new(RadioKm, c.ObtenidoEn,
            // Un río largo tiene varias estaciones con aviso: basta el más grave y cercano.
            [.. cercanos.DistinctBy(a => a.Rio)]);
    }
}
