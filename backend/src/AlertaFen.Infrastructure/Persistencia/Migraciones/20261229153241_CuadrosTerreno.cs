using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlertaFen.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class CuadrosTerreno : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cuadro_terreno",
                columns: table => new
                {
                    capa_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    z = table.Column<int>(type: "integer", nullable: false),
                    x = table.Column<int>(type: "integer", nullable: false),
                    y = table.Column<int>(type: "integer", nullable: false),
                    imagen = table.Column<byte[]>(type: "bytea", nullable: false),
                    obtenido_el = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cuadro_terreno", x => new { x.capa_id, x.z, x.x, x.y });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cuadro_terreno");
        }
    }
}
