using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlertaFen.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ReporteSalud : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reporte_salud",
                columns: table => new
                {
                    enfermedad = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    anio = table.Column<int>(type: "integer", nullable: false),
                    corte = table.Column<DateOnly>(type: "date", nullable: false),
                    obtenido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    por_distrito = table.Column<string>(type: "jsonb", nullable: false),
                    por_semana = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reporte_salud", x => x.enfermedad);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reporte_salud");
        }
    }
}
