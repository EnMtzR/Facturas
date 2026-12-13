using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PagosYComplementos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PaymentRecordId",
                table: "IntentosDeTimbrado",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Pagos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClienteId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClienteRfc = table.Column<string>(type: "TEXT", maxLength: 13, nullable: false),
                    ClienteLegalName = table.Column<string>(type: "TEXT", maxLength: 254, nullable: false),
                    PaymentDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FormaPago = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Moneda = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Total = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    OperationNumber = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    IsStampUncertain = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pagos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ComplementosPago",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PaymentRecordId = table.Column<int>(type: "INTEGER", nullable: false),
                    Uuid = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Folio = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ProviderInvoiceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    StampedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CancellationReason = table.Column<string>(type: "TEXT", maxLength: 2, nullable: true),
                    ReplacementUuid = table.Column<string>(type: "TEXT", maxLength: 36, nullable: true),
                    CancellationRequestedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancellationMessage = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    CancellationAcknowledgement = table.Column<string>(type: "TEXT", nullable: true),
                    CancelableStatus = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    StatusCheckedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EmailStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    EmailRecipient = table.Column<string>(type: "TEXT", maxLength: 254, nullable: true),
                    EmailFailureReason = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    EmailSentAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComplementosPago", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ComplementosPago_Pagos_PaymentRecordId",
                        column: x => x.PaymentRecordId,
                        principalTable: "Pagos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DocumentosPago",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PaymentRecordId = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    IssuedInvoiceId = table.Column<int>(type: "INTEGER", nullable: false),
                    InvoiceUuid = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    InvoiceFolio = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    InvoiceSeries = table.Column<string>(type: "TEXT", maxLength: 25, nullable: false),
                    InvoiceCurrency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Partiality = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousBalance = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    RemainingBalance = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    TaxBase = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false),
                    TaxRate = table.Column<decimal>(type: "TEXT", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentosPago", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentosPago_Pagos_PaymentRecordId",
                        column: x => x.PaymentRecordId,
                        principalTable: "Pagos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IntentosDeTimbrado_PaymentRecordId",
                table: "IntentosDeTimbrado",
                column: "PaymentRecordId",
                unique: true,
                filter: "\"Status\" IN (0, 3)");

            migrationBuilder.CreateIndex(
                name: "IX_ComplementosPago_PaymentRecordId",
                table: "ComplementosPago",
                column: "PaymentRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ComplementosPago_Uuid",
                table: "ComplementosPago",
                column: "Uuid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosPago_IssuedInvoiceId",
                table: "DocumentosPago",
                column: "IssuedInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosPago_PaymentRecordId",
                table: "DocumentosPago",
                column: "PaymentRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_ClienteId",
                table: "Pagos",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagos_PaymentDate",
                table: "Pagos",
                column: "PaymentDate");

            migrationBuilder.AddForeignKey(
                name: "FK_IntentosDeTimbrado_Pagos_PaymentRecordId",
                table: "IntentosDeTimbrado",
                column: "PaymentRecordId",
                principalTable: "Pagos",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_IntentosDeTimbrado_Pagos_PaymentRecordId",
                table: "IntentosDeTimbrado");

            migrationBuilder.DropTable(
                name: "ComplementosPago");

            migrationBuilder.DropTable(
                name: "DocumentosPago");

            migrationBuilder.DropTable(
                name: "Pagos");

            migrationBuilder.DropIndex(
                name: "IX_IntentosDeTimbrado_PaymentRecordId",
                table: "IntentosDeTimbrado");

            migrationBuilder.DropColumn(
                name: "PaymentRecordId",
                table: "IntentosDeTimbrado");
        }
    }
}
