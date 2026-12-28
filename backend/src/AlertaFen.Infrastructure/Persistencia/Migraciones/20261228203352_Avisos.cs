using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AlertaFen.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Avisos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "emision_aviso",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    capa_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    verificado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_emision_aviso", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "zona_aviso",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    emision_id = table.Column<int>(type: "integer", nullable: false),
                    nivel = table.Column<int>(type: "integer", nullable: false),
                    geometria = table.Column<Geometry>(type: "geometry(Geometry,4326)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_zona_aviso", x => x.id);
                    table.ForeignKey(
                        name: "FK_zona_aviso_emision_aviso_emision_id",
                        column: x => x.emision_id,
                        principalTable: "emision_aviso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_emision_aviso_capa_id_fecha",
                table: "emision_aviso",
                columns: new[] { "capa_id", "fecha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_zona_aviso_emision_id",
                table: "zona_aviso",
                column: "emision_id");

            migrationBuilder.CreateIndex(
                name: "IX_zona_aviso_geometria",
                table: "zona_aviso",
                column: "geometria")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "zona_aviso");

            migrationBuilder.DropTable(
                name: "emision_aviso");
        }
    }
}
