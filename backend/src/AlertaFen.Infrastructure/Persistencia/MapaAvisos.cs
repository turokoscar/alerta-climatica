using AlertaFen.Application.Mapa;
using Microsoft.EntityFrameworkCore;

namespace AlertaFen.Infrastructure.Persistencia;

public sealed class MapaAvisos(AlertaFenDbContext db) : IMapaAvisos
{
    public async Task<IReadOnlyList<FormaAviso>?> ObtenerAsync(
        string capaId, DateOnly fecha, Cuadro cuadro, CancellationToken ct)
    {
        var ids = await db.Emisiones.Where(e => e.CapaId == capaId && e.Fecha == fecha).Select(e => e.Id).ToArrayAsync(ct);
        return ids.Length == 0 ? null : await FormasAsync(ids, cuadro, ct);
    }

    public async Task<IReadOnlyList<FormaAviso>?> MeteorologicosAsync(DateOnly fecha, Cuadro cuadro, CancellationToken ct)
    {
        var ids = await MeteorologicosRepositorio.Dias(db).Where(e => e.Fecha == fecha).Select(e => e.Id).ToArrayAsync(ct);
        return ids.Length == 0 ? null : await FormasAsync(ids, cuadro, ct);
    }

    private async Task<IReadOnlyList<FormaAviso>> FormasAsync(int[] ids, Cuadro cuadro, CancellationToken ct)
    {
        // El nivel 1 no es un aviso. Se recorta antes de reproyectar: hay polígonos de 22 000 vértices.
        return await db.Database.SqlQuery<FormaAviso>($"""
            WITH cuadro AS MATERIALIZED (
                SELECT ST_TileEnvelope({cuadro.Z}, {cuadro.X}, {cuadro.Y}) AS metros,
                       ST_Transform(ST_TileEnvelope({cuadro.Z}, {cuadro.X}, {cuadro.Y}, margin => 0.05), 4326) AS grados),
            formas AS (
                SELECT z.nivel, ST_AsMVTGeom(
                    ST_Transform(ST_ClipByBox2D(z.geometria, c.grados::box2d), 3857), c.metros, 1024, 24, true) AS g
                FROM zona_aviso z, cuadro c
                WHERE z.emision_id = ANY({ids}) AND z.nivel > 1 AND z.geometria && c.grados)
            SELECT nivel AS "Nivel", string_agg(ST_AsSVG(ST_Scale(g, 1, -1), 1, 0), ' ') AS "Trazo"
            FROM formas WHERE g IS NOT NULL
            GROUP BY nivel ORDER BY nivel
            """).ToListAsync(ct);
    }
}
