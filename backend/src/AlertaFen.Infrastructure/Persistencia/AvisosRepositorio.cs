using AlertaFen.Application.Avisos;
using AlertaFen.Domain.Avisos;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace AlertaFen.Infrastructure.Persistencia;

/// <summary>Usa un contexto por operación: las capas se consultan en paralelo y DbContext no lo admite.</summary>
public sealed class AvisosRepositorio(IDbContextFactory<AlertaFenDbContext> fabrica) : IAvisosRepositorio
{
    public async Task<AvisoEnLugar?> ObtenerAsync(
        string capaId, DateOnly fecha, Geometry lugar, double? precisionMetros, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        var emision = await db.Emisiones.AsNoTracking()
            .Where(e => e.CapaId == capaId && e.Fecha == fecha)
            .Select(e => new { e.Id, e.VerificadoEn }).SingleOrDefaultAsync(ct);
        if (emision is null) return null;

        var radio = precisionMetros ?? 0;
        var niveles = await db.Database.SqlQuery<int>($"""
            WITH area AS MATERIALIZED (
                SELECT CASE WHEN {radio} > 0 THEN ST_Buffer({lugar}::geography, {radio})::geometry ELSE {lugar} END AS g)
            SELECT DISTINCT z.nivel AS "Value"
            FROM zona_aviso z, area
            WHERE z.emision_id = {emision.Id} AND ST_Intersects(z.geometria, area.g)
            """).ToListAsync(ct);
        return new AvisoEnLugar(emision.VerificadoEn, niveles);
    }

    public async Task<DateTimeOffset?> VerificadoEnAsync(string capaId, DateOnly fecha, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        return await db.Emisiones.Where(e => e.CapaId == capaId && e.Fecha == fecha)
            .Select(e => (DateTimeOffset?)e.VerificadoEn).SingleOrDefaultAsync(ct);
    }

    public async Task GuardarAsync(
        string capaId, IReadOnlyList<ZonaDescargada> zonas, DateOnly desde, DateTimeOffset ahora, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var fechas = zonas.Select(z => z.Fecha).Distinct().ToList();
        await db.Emisiones.Where(e => e.CapaId == capaId && (e.Fecha < desde || fechas.Contains(e.Fecha))).ExecuteDeleteAsync(ct);
        // Si la fuente ya publica solo mañana, el aviso de hoy sigue siendo el último para hoy.
        await db.Emisiones.Where(e => e.CapaId == capaId).ExecuteUpdateAsync(u => u.SetProperty(e => e.VerificadoEn, ahora), ct);

        db.ChangeTracker.AutoDetectChangesEnabled = false;
        db.Emisiones.AddRange(zonas.Where(z => z.Fecha >= desde).GroupBy(z => z.Fecha).Select(g => new EmisionAviso
        {
            CapaId = capaId,
            Fecha = g.Key,
            VerificadoEn = ahora,
            Zonas = [.. g.Select(z => new ZonaAviso { Nivel = z.Nivel, Geometria = z.Geometria })]
        }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
