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
}
