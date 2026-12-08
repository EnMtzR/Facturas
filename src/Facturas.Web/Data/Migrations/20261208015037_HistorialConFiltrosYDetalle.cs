using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class HistorialConFiltrosYDetalle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OriginCfdiUuid",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 36,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginCfdiUuid",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 36,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConceptosFacturaEmitida",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductSatKey = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    UnitKey = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    UnitValue = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    TaxRate = table.Column<decimal>(type: "TEXT", precision: 5, scale: 4, nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    Tax = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    IssuedInvoiceId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConceptosFacturaEmitida", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConceptosFacturaEmitida_FacturasEmitidas_IssuedInvoiceId",
                        column: x => x.IssuedInvoiceId,
                        principalTable: "FacturasEmitidas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConceptosFacturaEmitida_IssuedInvoiceId",
                table: "ConceptosFacturaEmitida",
                column: "IssuedInvoiceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConceptosFacturaEmitida");

            migrationBuilder.DropColumn(
                name: "OriginCfdiUuid",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "OriginCfdiUuid",
                table: "BorradoresFactura");
        }
    }
}
