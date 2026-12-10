using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class DatosFiscalesPorFactura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FormaPago",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "01");

            migrationBuilder.AddColumn<string>(
                name: "MetodoPago",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "PUE");

            migrationBuilder.AddColumn<string>(
                name: "Moneda",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "MXN");

            migrationBuilder.AddColumn<decimal>(
                name: "TipoCambio",
                table: "FacturasEmitidas",
                type: "TEXT",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "UsoCfdi",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 4,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "FormaPago",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "01");

            migrationBuilder.AddColumn<string>(
                name: "MetodoPago",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "PUE");

            migrationBuilder.AddColumn<string>(
                name: "Moneda",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "MXN");

            migrationBuilder.AddColumn<decimal>(
                name: "TipoCambio",
                table: "BorradoresFactura",
                type: "TEXT",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "UsoCfdi",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 4,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FormaPago",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "MetodoPago",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "Moneda",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "TipoCambio",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "UsoCfdi",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "FormaPago",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "MetodoPago",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "Moneda",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "TipoCambio",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "UsoCfdi",
                table: "BorradoresFactura");
        }
    }
}
