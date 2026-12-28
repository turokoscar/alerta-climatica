namespace AlertaFen.Application.Clima;

/// <summary>Ordenado de menor a mayor importancia: en un tramo se muestra el más importante.</summary>
public enum Cielo { Despejado, Parcial, Nublado, Niebla, Llovizna, Lluvia, Nieve, Tormenta }

public sealed record PronosticoDia(DateOnly Fecha, double Maxima, double Minima, double LluviaMm, Cielo Cielo);

/// <param name="Hora">Hora del Perú.</param>
/// <param name="LluviaMm">Lluvia acumulada durante la hora anterior.</param>
public sealed record PronosticoHora(DateTime Hora, double Temperatura, double LluviaMm, Cielo Cielo);

/// <summary>Debe cubrir hoy y mañana.</summary>
public sealed record Pronostico(IReadOnlyList<PronosticoDia> Dias, IReadOnlyList<PronosticoHora> Horas);

public interface IFuenteClima
{
    /// <summary>Recibe coordenadas ya redondeadas: se envían a un tercero.</summary>
    Task<Pronostico> ObtenerAsync(double latitud, double longitud, CancellationToken ct);
}
