using AlertaFen.Application.Mapa;

namespace AlertaFen.Infrastructure.Fuentes.Ingemmet;

public sealed record CuadroGuardado(byte[] Imagen, DateOnly ObtenidoEl)
{
    /// <summary>El terreno casi no cambia: pasado este tiempo se vuelve a pedir, pero la copia sigue sirviendo de respaldo.</summary>
    private const int DiasVigente = 30;

    public bool Vigente(DateOnly hoy) => hoy.DayNumber - ObtenidoEl.DayNumber < DiasVigente;
}

public interface ICopiaTerreno
{
    /// <summary>Los cuadros deben ser del mismo nivel de acercamiento. Puede devolver más de los pedidos.</summary>
    Task<IReadOnlyDictionary<Cuadro, CuadroGuardado>> LeerAsync(string capaId, IReadOnlyList<Cuadro> cuadros, CancellationToken ct);
    Task GuardarAsync(string capaId, Cuadro cuadro, CuadroGuardado copia, CancellationToken ct);
}
