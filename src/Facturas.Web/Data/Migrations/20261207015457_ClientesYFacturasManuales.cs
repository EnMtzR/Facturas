using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClientesYFacturasManuales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BorradoresFactura",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BorradoresFactura", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Clientes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Rfc = table.Column<string>(type: "TEXT", maxLength: 13, nullable: false),
                    LegalName = table.Column<string>(type: "TEXT", maxLength: 254, nullable: false),
                    PostalCode = table.Column<string>(type: "TEXT", maxLength: 5, nullable: false),
                    RegimenFiscal = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    UsoCfdi = table.Column<string>(type: "TEXT", maxLength: 4, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 254, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clientes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FacturasEmitidas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Uuid = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Folio = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    IssuedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ClienteId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClienteRfc = table.Column<string>(type: "TEXT", maxLength: 13, nullable: false),
                    ClienteLegalName = table.Column<string>(type: "TEXT", maxLength: 254, nullable: false),
                    Subtotal = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Taxes = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacturasEmitidas", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConceptosBorrador",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    DraftInvoiceRecordId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductSatKey = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    UnitKey = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    UnitValue = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    TaxRate = table.Column<decimal>(type: "TEXT", precision: 5, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptosBorrador", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptosBorrador_BorradoresFactura_DraftInvoiceRecordId",
                        column: x => x.DraftInvoiceRecordId,
                        principalTable: "BorradoresFactura",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConceptosBorrador_DraftInvoiceRecordId",
                table: "ConceptosBorrador",
                column: "DraftInvoiceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturasEmitidas_Uuid",
                table: "FacturasEmitidas",
                column: "Uuid",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Clientes");

            migrationBuilder.DropTable(
                name: "ConceptosBorrador");

            migrationBuilder.DropTable(
                name: "FacturasEmitidas");

            migrationBuilder.DropTable(
                name: "BorradoresFactura");
        }
    }
}
