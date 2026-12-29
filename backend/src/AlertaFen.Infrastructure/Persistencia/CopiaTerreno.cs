using AlertaFen.Application.Mapa;
using AlertaFen.Domain.Terreno;
using AlertaFen.Infrastructure.Fuentes.Ingemmet;
using Microsoft.EntityFrameworkCore;

namespace AlertaFen.Infrastructure.Persistencia;

public sealed class CopiaTerreno(IDbContextFactory<AlertaFenDbContext> fabrica) : ICopiaTerreno
{
    public async Task<IReadOnlyDictionary<Cuadro, CuadroGuardado>> LeerAsync(
        string capaId, IReadOnlyList<Cuadro> cuadros, CancellationToken ct)
    {
        var (z, xs, ys) = (cuadros[0].Z, cuadros.Select(c => c.X).Distinct().ToList(), cuadros.Select(c => c.Y).Distinct().ToList());
        await using var db = await fabrica.CreateDbContextAsync(ct);
        var filas = await db.CuadrosTerreno.AsNoTracking()
            .Where(t => t.CapaId == capaId && t.Z == z && xs.Contains(t.X) && ys.Contains(t.Y)).ToListAsync(ct);
        return filas.ToDictionary(t => new Cuadro(t.Z, t.X, t.Y), t => new CuadroGuardado(t.Imagen, t.ObtenidoEl));
    }

    public async Task GuardarAsync(string capaId, Cuadro c, CuadroGuardado copia, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO cuadro_terreno (capa_id, z, x, y, imagen, obtenido_el)
            VALUES ({capaId}, {c.Z}, {c.X}, {c.Y}, {copia.Imagen}, {copia.ObtenidoEl})
            ON CONFLICT (capa_id, z, x, y) DO UPDATE SET imagen = excluded.imagen, obtenido_el = excluded.obtenido_el
            """, ct);
    }
}
