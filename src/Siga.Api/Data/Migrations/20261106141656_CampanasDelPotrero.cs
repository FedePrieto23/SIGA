using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Siga.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class CampanasDelPotrero : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Campanas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PotreroId = table.Column<int>(type: "INTEGER", nullable: false),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    NombreNormalizado = table.Column<string>(type: "TEXT", nullable: false),
                    Cultivo = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    FechaInicio = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    FechaCierre = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    ResultadoCierre = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    ProduccionKg = table.Column<decimal>(type: "TEXT", nullable: true),
                    MotivoCierre = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Campanas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Campanas_Potreros_PotreroId",
                        column: x => x.PotreroId,
                        principalTable: "Potreros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Campanas_PotreroId_NombreNormalizado",
                table: "Campanas",
                columns: new[] { "PotreroId", "NombreNormalizado" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Campanas");
        }
    }
}
