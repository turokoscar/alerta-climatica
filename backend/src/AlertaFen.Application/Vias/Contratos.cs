namespace AlertaFen.Application.Vias;

public enum Paso { Interrumpido, Restringido, PorConfirmar }

/// <param name="Tipo">Tal como lo publica Provías Nacional.</param>
public sealed record EmergenciaVial(double Lat, double Lon, Paso Paso, string Tipo, string Ruta, string? Sector, DateOnly? Fecha);

public sealed record EmergenciasViales(IReadOnlyList<EmergenciaVial> Lista, DateTimeOffset ObtenidoEn, bool Desactualizado);

public interface IFuenteVias
{
    /// <summary>Emergencias activas de todo el país: la ubicación de la persona nunca se envía a la fuente.</summary>
    Task<EmergenciasViales> ObtenerAsync(CancellationToken ct);
}
