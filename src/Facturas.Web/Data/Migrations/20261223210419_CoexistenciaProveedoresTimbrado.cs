using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class CoexistenciaProveedoresTimbrado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProviderName",
                table: "IntentosDeTimbrado",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Fiscalapi");

            migrationBuilder.AddColumn<string>(
                name: "Series",
                table: "IntentosDeTimbrado",
                type: "TEXT",
                maxLength: 25,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmisorRfc",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 13,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<byte[]>(
                name: "PdfContent",
                table: "FacturasEmitidas",
                type: "BLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderName",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Fiscalapi");

            migrationBuilder.AddColumn<byte[]>(
                name: "XmlContent",
                table: "FacturasEmitidas",
                type: "BLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmisorRfc",
                table: "ComplementosPago",
                type: "TEXT",
                maxLength: 13,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<byte[]>(
                name: "PdfContent",
                table: "ComplementosPago",
                type: "BLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderName",
                table: "ComplementosPago",
                type: "TEXT",
                maxLength: 30,
                nullable: false,
                defaultValue: "Fiscalapi");

            migrationBuilder.AddColumn<string>(
                name: "ReceptorRfc",
                table: "ComplementosPago",
                type: "TEXT",
                maxLength: 13,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "Total",
                table: "ComplementosPago",
                type: "TEXT",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<byte[]>(
                name: "XmlContent",
                table: "ComplementosPago",
                type: "BLOB",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProviderName",
                table: "IntentosDeTimbrado");

            migrationBuilder.DropColumn(
                name: "Series",
                table: "IntentosDeTimbrado");

            migrationBuilder.DropColumn(
                name: "EmisorRfc",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "PdfContent",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "ProviderName",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "XmlContent",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "EmisorRfc",
                table: "ComplementosPago");

            migrationBuilder.DropColumn(
                name: "PdfContent",
                table: "ComplementosPago");

            migrationBuilder.DropColumn(
                name: "ProviderName",
                table: "ComplementosPago");

            migrationBuilder.DropColumn(
                name: "ReceptorRfc",
                table: "ComplementosPago");

            migrationBuilder.DropColumn(
                name: "Total",
                table: "ComplementosPago");

            migrationBuilder.DropColumn(
                name: "XmlContent",
                table: "ComplementosPago");
        }
    }
}
