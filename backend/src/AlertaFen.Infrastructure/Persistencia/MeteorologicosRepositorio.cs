using AlertaFen.Application.Avisos;
using AlertaFen.Domain.Avisos;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace AlertaFen.Infrastructure.Persistencia;

public sealed class MeteorologicosRepositorio(IDbContextFactory<AlertaFenDbContext> fabrica) : IMeteorologicosRepositorio
{
    public async Task<IReadOnlySet<int>> ConocidosAsync(int anio, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        return await db.Meteorologicos.Where(a => a.Anio == anio).Select(a => a.Numero).ToHashSetAsync(ct);
    }

    public async Task RegistrarAsync(int anio, int numero, bool esLluvia, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        // Se conserva la última revisión completa: registrar uno no significa haber buscado todos.
        var revisado = await db.Meteorologicos.MaxAsync(a => (DateTimeOffset?)a.RevisadoEn, ct) ?? DateTimeOffset.UnixEpoch;
        db.Meteorologicos.Add(new() { Anio = anio, Numero = numero, EsLluvia = esLluvia, RevisadoEn = revisado });
        await db.SaveChangesAsync(ct);
    }

    public async Task MarcarRevisionAsync(DateTimeOffset ahora, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await db.Meteorologicos.OrderByDescending(a => a.Anio).ThenByDescending(a => a.Numero).Take(1)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.RevisadoEn, ahora), ct);
    }

    public async Task<DateTimeOffset?> RevisadoEnAsync(CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        return await db.Meteorologicos.MaxAsync(a => (DateTimeOffset?)a.RevisadoEn, ct);
    }

    public async Task<IReadOnlyList<DiaGuardado>> DiasAsync(DateOnly desde, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        var dias = await Dias(db).Where(e => e.Fecha >= desde).Select(e => new { e.CapaId, e.Fecha, e.VerificadoEn }).ToListAsync(ct);
        return [.. dias.Select(d => new DiaGuardado(ClaveMeteo.Leer(d.CapaId), d.Fecha, d.VerificadoEn))];
    }

    public async Task GuardarDiaAsync(
        ClaveMeteo clave, DateOnly fecha, IReadOnlyList<ZonaDescargada> zonas, DateTimeOffset ahora, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var id = clave.ToString();
        await db.Emisiones.Where(e => e.CapaId == id).ExecuteDeleteAsync(ct);
        db.Emisiones.Add(new()
        {
            CapaId = id, Fecha = fecha, VerificadoEn = ahora,
            Zonas = [.. zonas.Select(z => new ZonaAviso { Nivel = z.Nivel, Geometria = z.Geometria })]
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task ConfirmarDiaAsync(ClaveMeteo clave, DateTimeOffset ahora, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        var id = clave.ToString();
        await db.Emisiones.Where(e => e.CapaId == id).ExecuteUpdateAsync(u => u.SetProperty(e => e.VerificadoEn, ahora), ct);
    }

    public async Task EliminarDiaAsync(ClaveMeteo clave, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        var id = clave.ToString();
        await db.Emisiones.Where(e => e.CapaId == id).ExecuteDeleteAsync(ct);
    }

    public async Task EliminarAnterioresAsync(DateOnly fecha, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await Dias(db).Where(e => e.Fecha < fecha).ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<NivelEnFecha>> NivelesAsync(
        DateOnly desde, Geometry lugar, double? precisionMetros, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        var ids = await Dias(db).Where(e => e.Fecha >= desde).Select(e => e.Id).ToArrayAsync(ct);
        if (ids.Length == 0) return [];

        var radio = precisionMetros ?? 0;
        return await db.Database.SqlQuery<NivelEnFecha>($"""
            WITH area AS MATERIALIZED (
                SELECT CASE WHEN {radio} > 0 THEN ST_Buffer({lugar}::geography, {radio})::geometry ELSE {lugar} END AS g)
            SELECT DISTINCT e.fecha AS "Fecha", z.nivel AS "Nivel"
            FROM zona_aviso z JOIN emision_aviso e ON e.id = z.emision_id, area
            WHERE e.id = ANY({ids}) AND ST_Intersects(z.geometria, area.g)
            """).ToListAsync(ct);
    }

    internal static IQueryable<EmisionAviso> Dias(AlertaFenDbContext db) =>
        db.Emisiones.Where(e => e.CapaId.StartsWith(ClaveMeteo.Prefijo));
}
