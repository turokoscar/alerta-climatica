using System.Globalization;
using AlertaFen.Application.Avisos;

namespace AlertaFen.Infrastructure.Fuentes.Senamhi;

/// <summary>Lee una capa de avisos de 24 horas.</summary>
public sealed class DescargaAvisosSenamhi(IHttpClientFactory clientes, string capaId, string capaWfs) : IDescargaAvisos
{
    public const string Cliente = "senamhi";

    public string CapaId => capaId;

    public async Task<DateOnly?> FechaPublicadaAsync(CancellationToken ct)
    {
        var r = await WfsSenamhi.PedirAsync(clientes.CreateClient(Cliente), capaWfs, "&propertyName=fecha&maxFeatures=1", ct);
        return r.Features.Count == 0 ? null : Fecha(r.Features[0]);
    }

    public async Task<IReadOnlyList<ZonaDescargada>> DescargarAsync(CancellationToken ct)
    {
        var r = await WfsSenamhi.PedirCompletaAsync(clientes.CreateClient(Cliente), capaWfs, "&propertyName=nivel,fecha,geom", ct);
        return [.. r.Features.Select(f => new ZonaDescargada(Fecha(f), f.Nivel, f.Zona()))];
    }

    // Llega como "2026-12-28Z".
    private static DateOnly Fecha(WfsSenamhi.Elemento f) =>
        DateOnly.ParseExact(f.Properties.Fecha?[..Math.Min(10, f.Properties.Fecha.Length)] ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
