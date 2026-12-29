using AlertaFen.Domain.Capas;

namespace AlertaFen.Application.Avisos;

/// <summary>
/// SENAMHI da a estos avisos 24 horas de vigencia, no el día calendario. La capa solo trae la fecha, así que
/// la hora sale de su web: la lluvia se emite a las 11:00; el de huaicos rige de 13:00 a 12:00 del día siguiente.
/// </summary>
public static class Vigencia
{
    private static int HoraFin(string capaId) => capaId == CatalogoCapas.ActivacionQuebradas.Id ? 12 : 11;

    public static DateTimeOffset Fin(string capaId, DateOnly fecha) =>
        new(fecha.AddDays(1), new TimeOnly(HoraFin(capaId), 0), HoraPeru.Desfase);

    /// <summary>
    /// Fechas de los avisos que se pueden mostrar, del más nuevo al más antiguo. Si SENAMHI se demora en publicar,
    /// se sigue usando el último, marcado como vencido, hasta 24 horas después de su vencimiento.
    /// </summary>
    public static IReadOnlyList<DateOnly> FechasUtiles(this TimeProvider reloj, string capaId)
    {
        var hoy = reloj.Hoy();
        var ayer = hoy.AddDays(-1);
        return reloj.GetUtcNow() < Fin(capaId, ayer) ? [hoy, ayer, ayer.AddDays(-1)] : [hoy, ayer];
    }
}
