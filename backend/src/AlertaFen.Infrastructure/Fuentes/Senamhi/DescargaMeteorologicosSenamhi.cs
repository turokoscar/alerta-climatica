using AlertaFen.Application.Avisos;

namespace AlertaFen.Infrastructure.Fuentes.Senamhi;

/// <summary>Lee los avisos meteorológicos, que se piden por número, día y año.</summary>
public sealed class DescargaMeteorologicosSenamhi(IHttpClientFactory clientes) : IDescargaMeteorologicos
{
    private const string Capa = "g_aviso:view_aviso";
    // Observados el 29/12/2026: 1, precipitaciones en costa y sierra; 2, lluvia en la selva. Viento y temperatura usan otros.
    private static readonly HashSet<string> Lluvia = ["1", "2"];
    // Así aparecen los días del aviso 540 desde que lo reemplazó el 541; los vigentes tienen 3.
    private const int Reemplazado = 5;

    public async Task<DiaMeteo?> LeerAsync(ClaveMeteo clave, CancellationToken ct)
    {
        var r = await WfsSenamhi.PedirAsync(Cliente(), Capa, $"&propertyName=nivel,cod_fen,fech_ini,pub{Filtro(clave)}", ct);
        if (r.Features.Count == 0) return null;
        var p = r.Features[0].Properties;
        return new(Fecha(p), Lluvia.Contains(p.CodigoFenomeno?.Trim() ?? ""), r.Features.All(f => f.Properties.Pub == Reemplazado));
    }

    public async Task<IReadOnlyList<ZonaDescargada>> DescargarAsync(ClaveMeteo clave, CancellationToken ct)
    {
        var r = await WfsSenamhi.PedirCompletaAsync(Cliente(), Capa, $"&propertyName=nivel,fech_ini,geom{Filtro(clave)}", ct);
        return [.. r.Features.Select(f => new ZonaDescargada(Fecha(f.Properties), f.Nivel, f.Zona()))];
    }

    private HttpClient Cliente() => clientes.CreateClient(DescargaAvisosSenamhi.Cliente);

    private static string Filtro(ClaveMeteo c) => $"&viewparams=qry:{c.Numero}_{c.Mapa}_{c.Anio}";

    // Llega en UTC: el día empieza a las 05:00Z.
    private static DateOnly Fecha(WfsSenamhi.Propiedades p) =>
        p.Inicio is { } i ? HoraPeru.Dia(i) : throw new InvalidDataException("El aviso no trae fecha de inicio.");
}
