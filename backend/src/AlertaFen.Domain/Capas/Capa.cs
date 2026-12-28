namespace AlertaFen.Domain.Capas;

/// <summary>Un aviso rige hoy; el peligro del terreno es permanente. Nunca se combinan en un solo puntaje.</summary>
public enum TipoCapa { Aviso, Terreno }

public sealed record Capa(string Id, string Nombre, TipoCapa Tipo, string Fuente, string? Escala);

public static class CatalogoCapas
{
    public static readonly Capa Lluvia24h =
        new("lluvia_24h", "Lluvia fuerte", TipoCapa.Aviso, "SENAMHI", null);

    public static readonly Capa ActivacionQuebradas =
        new("activacion_quebradas", "Huaicos", TipoCapa.Aviso, "SENAMHI", "Distrital");

    public static readonly Capa InundacionFluvial =
        new("inundacion_fluvial", "Inundación por crecida de ríos", TipoCapa.Terreno, "INGEMMET", "1:1000000");

    public static readonly Capa MovimientosMasa =
        new("movimientos_masa", "Derrumbes y huaicos", TipoCapa.Terreno, "INGEMMET", "Regional");

    public static readonly Capa ZonasCriticas =
        new("zonas_criticas", "Zonas críticas ante El Niño", TipoCapa.Terreno, "INGEMMET", null);

    public static IReadOnlyList<Capa> Todas { get; } =
        [Lluvia24h, ActivacionQuebradas, ZonasCriticas, InundacionFluvial, MovimientosMasa];
}
