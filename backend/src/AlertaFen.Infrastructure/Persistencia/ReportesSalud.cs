using AlertaFen.Application.Salud;
using AlertaFen.Domain.Salud;
using Microsoft.EntityFrameworkCore;

namespace AlertaFen.Infrastructure.Persistencia;

public sealed class ReportesSalud(IDbContextFactory<AlertaFenDbContext> fabrica) : IReportesSalud
{
    public async Task<IReadOnlyList<ReporteSalud>> LeerAsync(CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        return await db.ReportesSalud.AsNoTracking().ToListAsync(ct);
    }

    public async Task GuardarAsync(IReadOnlyList<ReporteSalud> reportes, CancellationToken ct)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.ReportesSalud.ExecuteDeleteAsync(ct);
        db.ReportesSalud.AddRange(reportes);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
