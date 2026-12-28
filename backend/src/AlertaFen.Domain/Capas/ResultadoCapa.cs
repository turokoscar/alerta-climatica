namespace AlertaFen.Domain.Capas;

public enum EstadoDato { Ok, Desactualizado, SinDato, NoDisponible }

public enum MotivoSinDato { FueraDeCobertura, SinCruce, SinClasificar, NoDeterminado }

/// <summary>Nivel tal como lo publica la entidad; las escalas de distintas capas no son comparables.</summary>
public sealed record NivelPeligro(int Codigo, string Etiqueta);

/// <summary>Resultado de una capa. Solo se crea con los métodos de fábrica, que impiden estados contradictorios.</summary>
public sealed record ResultadoCapa
{
    private ResultadoCapa() { }

    public required Capa Capa { get; init; }
    public required EstadoDato Estado { get; init; }
    public MotivoSinDato? Motivo { get; private init; }
    public IReadOnlyList<NivelPeligro> Niveles { get; private init; } = [];
    /// <summary>Fecha declarada por la entidad; null si no la informa.</summary>
    public DateOnly? FechaDato { get; private init; }
    /// <summary>Momento en que la API obtuvo el dato.</summary>
    public DateTimeOffset? ObtenidoEn { get; private init; }
    /// <summary>False si la fuente recortó la respuesta.</summary>
    public bool Completo { get; private init; } = true;

    public static ResultadoCapa ConDato(
        Capa capa, IReadOnlyList<NivelPeligro> niveles, DateTimeOffset obtenidoEn,
        DateOnly? fechaDato = null, bool desactualizado = false, bool completo = true)
    {
        if (niveles.Count == 0)
            throw new ArgumentException("Un resultado con dato necesita al menos un nivel.", nameof(niveles));

        return new ResultadoCapa
        {
            Capa = capa,
            Estado = desactualizado ? EstadoDato.Desactualizado : EstadoDato.Ok,
            Niveles = niveles,
            ObtenidoEn = obtenidoEn,
            FechaDato = fechaDato,
            Completo = completo
        };
    }

    public static ResultadoCapa SinDato(
        Capa capa, MotivoSinDato motivo, DateTimeOffset obtenidoEn, DateOnly? fechaDato = null) =>
        new() { Capa = capa, Estado = EstadoDato.SinDato, Motivo = motivo, ObtenidoEn = obtenidoEn, FechaDato = fechaDato };

    public static ResultadoCapa NoDisponible(Capa capa) =>
        new() { Capa = capa, Estado = EstadoDato.NoDisponible, Completo = false };
}
