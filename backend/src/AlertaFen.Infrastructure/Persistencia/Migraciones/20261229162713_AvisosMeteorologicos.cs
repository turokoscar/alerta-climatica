using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlertaFen.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AvisosMeteorologicos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "aviso_meteorologico",
                columns: table => new
                {
                    anio = table.Column<int>(type: "integer", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    es_lluvia = table.Column<bool>(type: "boolean", nullable: false),
                    revisado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aviso_meteorologico", x => new { x.anio, x.numero });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aviso_meteorologico");
        }
    }
}
