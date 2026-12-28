using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace AlertaFen.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.CreateTable(
                name: "limite_nacional",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    geometria = table.Column<Geometry>(type: "geometry(Geometry,4326)", nullable: false),
                    fuente = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cargado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_limite_nacional", x => x.id);
                    table.CheckConstraint("ck_limite_nacional_unico", "id = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "limite_nacional");
        }
    }
}
