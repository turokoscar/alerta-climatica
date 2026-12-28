using AlertaFen.Domain.Territorio;
using Microsoft.EntityFrameworkCore;

namespace AlertaFen.Infrastructure.Persistencia;

public sealed class AlertaFenDbContext(DbContextOptions<AlertaFenDbContext> options) : DbContext(options)
{
    public DbSet<LimiteNacional> LimiteNacional => Set<LimiteNacional>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasPostgresExtension("postgis");
        b.Entity<LimiteNacional>(e =>
        {
            e.ToTable("limite_nacional", t => t.HasCheckConstraint("ck_limite_nacional_unico", "id = 1"));
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.Geometria).HasColumnName("geometria").HasColumnType("geometry(Geometry,4326)");
            e.Property(x => x.Fuente).HasColumnName("fuente").HasMaxLength(200);
            e.Property(x => x.CargadoEn).HasColumnName("cargado_en");
        });
    }
}
