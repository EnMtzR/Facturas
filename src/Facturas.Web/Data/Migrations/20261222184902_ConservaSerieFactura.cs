using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConservaSerieFactura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Series",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 25,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Series",
                table: "FacturasEmitidas");
        }
    }
}
