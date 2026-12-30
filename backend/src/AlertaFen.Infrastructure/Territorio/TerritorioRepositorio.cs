using AlertaFen.Application.Abstracciones;
using AlertaFen.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace AlertaFen.Infrastructure.Territorio;

public sealed class TerritorioRepositorio(AlertaFenDbContext db) : ITerritorioRepositorio
{
    // SQL directo: el área se calcula con geography para obtener metros, no grados.
    public async Task<EvaluacionTerritorio?> EvaluarAsync(Geometry geometria, CancellationToken ct) =>
        await db.Database.SqlQuery<EvaluacionTerritorio>($"""
            SELECT ST_Covers(geometria, {geometria}) AS "DentroDelPeru",
                   ST_Area({geometria}::geography) / 1000000.0 AS "AreaKm2"
            FROM limite_nacional
            """).SingleOrDefaultAsync(ct);

    // Los límites vecinos no encajan al milímetro: se ignora el distrito que ocupa menos del 1 % de la zona.
    public async Task<Lugar?> UbicarAsync(Geometry geometria, CancellationToken ct) =>
        await db.Database.SqlQuery<Lugar>($"""
            SELECT nombre AS "Distrito", provincia AS "Provincia", departamento AS "Departamento",
                   ST_Dimension({geometria}) = 2 AND count(*) OVER () > 1 AS "Otros"
            FROM (SELECT *, ST_Area(ST_Intersection(geometria, {geometria})) AS area
                  FROM distrito WHERE ST_Intersects(geometria, {geometria})) d
            WHERE area >= 0.01 * ST_Area({geometria})
            ORDER BY area DESC, id
            LIMIT 1
            """).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<DistritoEnLista>> ListarDistritosAsync(CancellationToken ct) =>
        await db.Distritos.OrderBy(d => d.Id)
            .Select(d => new DistritoEnLista(d.Id, d.Nombre, d.Provincia, d.Departamento)).ToListAsync(ct);

    // 0,001° son unos 100 m: reduce los límites de hasta 11 000 vértices sin cambiar el resultado de mapas regionales.
    public async Task<DistritoConLimite?> DistritoAsync(string ubigeo, CancellationToken ct) =>
        await db.Database.SqlQuery<DistritoConLimite>($"""
            SELECT nombre AS "Nombre", provincia AS "Provincia", departamento AS "Departamento",
                   ST_Multi(ST_SimplifyPreserveTopology(geometria, 0.001)) AS "Geometria"
            FROM distrito WHERE id = {ubigeo}
            """).SingleOrDefaultAsync(ct);
}
