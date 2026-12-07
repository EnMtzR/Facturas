using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class Factor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OriginalUnitValue",
                table: "ConceptosBorrador",
                type: "TEXT",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            // Los Conceptos que ya existían conservan como valor original el que tenían.
            migrationBuilder.Sql("UPDATE ConceptosBorrador SET OriginalUnitValue = UnitValue;");

            migrationBuilder.AddColumn<decimal>(
                name: "FactorValue",
                table: "BorradoresFactura",
                type: "TEXT",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsFactorApplied",
                table: "BorradoresFactura",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            // Los borradores creados antes de esta entrega no guardaban su origen. Se dejan
            // como captura manual para no ofrecer el Factor sobre borradores ya en curso.
            migrationBuilder.AddColumn<int>(
                name: "Origin",
                table: "BorradoresFactura",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Factores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Value = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Factores", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Factores");

            migrationBuilder.DropColumn(
                name: "OriginalUnitValue",
                table: "ConceptosBorrador");

            migrationBuilder.DropColumn(
                name: "FactorValue",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "IsFactorApplied",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "Origin",
                table: "BorradoresFactura");
        }
    }
}
