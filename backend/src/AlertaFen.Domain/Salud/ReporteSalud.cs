namespace AlertaFen.Domain.Salud;

/// <summary>Último reporte leído de una enfermedad. Son totales por distrito, sin datos de personas.</summary>
public sealed class ReporteSalud
{
    public required string Enfermedad { get; init; }
    public required int Anio { get; init; }
    /// <summary>Fecha hasta la que el Ministerio contó los casos.</summary>
    public required DateOnly Corte { get; init; }
    public required DateTimeOffset ObtenidoEn { get; init; }
    /// <summary>Casos confirmados y probables del año, por <see cref="ClaveDistrito"/>.</summary>
    public required Dictionary<string, int> PorDistrito { get; init; }
    /// <summary>Casos de cada semana del año, desde la primera, por departamento.</summary>
    public required Dictionary<string, int[]> PorSemana { get; init; }
}
