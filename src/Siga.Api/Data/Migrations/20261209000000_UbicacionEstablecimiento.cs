using Microsoft.EntityFrameworkCore.Migrations;

namespace Siga.Web.Data.Migrations;

public partial class UbicacionEstablecimiento : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "Latitud",
            table: "Establecimientos",
            type: "REAL",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Longitud",
            table: "Establecimientos",
            type: "REAL",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("Latitud", "Establecimientos");
        migrationBuilder.DropColumn("Longitud", "Establecimientos");
    }
}
