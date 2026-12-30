using AlertaFen.Domain.Avisos;
using System.Text.Json;
using AlertaFen.Domain.Salud;
using AlertaFen.Domain.Terreno;
using AlertaFen.Domain.Territorio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AlertaFen.Infrastructure.Persistencia;

public sealed class AlertaFenDbContext(DbContextOptions<AlertaFenDbContext> options) : DbContext(options)
{
    public DbSet<LimiteNacional> LimiteNacional => Set<LimiteNacional>();
    public DbSet<Distrito> Distritos => Set<Distrito>();
    public DbSet<EmisionAviso> Emisiones => Set<EmisionAviso>();
    public DbSet<AvisoMeteorologico> Meteorologicos => Set<AvisoMeteorologico>();
    public DbSet<CuadroTerreno> CuadrosTerreno => Set<CuadroTerreno>();

    public DbSet<ReporteSalud> ReportesSalud => Set<ReporteSalud>();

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
        b.Entity<Distrito>(e =>
        {
            e.ToTable("distrito");
            e.Property(x => x.Id).HasColumnName("id").HasMaxLength(6);
            e.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(100);
            e.Property(x => x.Provincia).HasColumnName("provincia").HasMaxLength(100);
            e.Property(x => x.Departamento).HasColumnName("departamento").HasMaxLength(100);
            e.Property(x => x.Geometria).HasColumnName("geometria").HasColumnType("geometry(Geometry,4326)");
            e.HasIndex(x => x.Geometria).HasMethod("gist");
        });
        b.Entity<EmisionAviso>(e =>
        {
            e.ToTable("emision_aviso");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.CapaId).HasColumnName("capa_id").HasMaxLength(50);
            e.Property(x => x.Fecha).HasColumnName("fecha");
            e.Property(x => x.VerificadoEn).HasColumnName("verificado_en");
            e.HasIndex(x => new { x.CapaId, x.Fecha }).IsUnique();
            e.HasMany(x => x.Zonas).WithOne().HasForeignKey(z => z.EmisionId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<AvisoMeteorologico>(e =>
        {
            e.ToTable("aviso_meteorologico");
            e.HasKey(x => new { x.Anio, x.Numero });
            e.Property(x => x.Anio).HasColumnName("anio");
            e.Property(x => x.Numero).HasColumnName("numero");
            e.Property(x => x.EsLluvia).HasColumnName("es_lluvia");
            e.Property(x => x.RevisadoEn).HasColumnName("revisado_en");
        });
        b.Entity<ReporteSalud>(e =>
        {
            e.ToTable("reporte_salud");
            e.HasKey(x => x.Enfermedad);
            e.Property(x => x.Enfermedad).HasColumnName("enfermedad").HasMaxLength(30);
            e.Property(x => x.Anio).HasColumnName("anio");
            e.Property(x => x.Corte).HasColumnName("corte");
            e.Property(x => x.ObtenidoEn).HasColumnName("obtenido_en");
            e.Property(x => x.PorDistrito).HasColumnName("por_distrito").HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                v => JsonSerializer.Deserialize<Dictionary<string, int>>(v, JsonSerializerOptions.Default)!,
                new ValueComparer<Dictionary<string, int>>(favorStructuralComparisons: false)); // Se reemplaza completo, nunca se modifica.
            e.Property(x => x.PorSemana).HasColumnName("por_semana").HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, JsonSerializerOptions.Default),
                v => JsonSerializer.Deserialize<Dictionary<string, int[]>>(v, JsonSerializerOptions.Default)!,
                new ValueComparer<Dictionary<string, int[]>>(favorStructuralComparisons: false));
        });
        b.Entity<CuadroTerreno>(e =>
        {
            e.ToTable("cuadro_terreno");
            e.HasKey(x => new { x.CapaId, x.Z, x.X, x.Y });
            e.Property(x => x.CapaId).HasColumnName("capa_id").HasMaxLength(50);
            e.Property(x => x.Z).HasColumnName("z");
            e.Property(x => x.X).HasColumnName("x");
            e.Property(x => x.Y).HasColumnName("y");
            e.Property(x => x.Imagen).HasColumnName("imagen");
            e.Property(x => x.ObtenidoEl).HasColumnName("obtenido_el");
        });
        b.Entity<ZonaAviso>(e =>
        {
            e.ToTable("zona_aviso");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.EmisionId).HasColumnName("emision_id");
            e.Property(x => x.Nivel).HasColumnName("nivel");
            e.Property(x => x.Geometria).HasColumnName("geometria").HasColumnType("geometry(Geometry,4326)");
            e.HasIndex(x => x.Geometria).HasMethod("gist");
        });
    }
}
