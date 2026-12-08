using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class StampIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsStampUncertain",
                table: "BorradoresFactura",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "IntentosDeTimbrado",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DraftInvoiceRecordId = table.Column<int>(type: "INTEGER", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "TEXT", nullable: false),
                    RequestBody = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Uuid = table.Column<string>(type: "TEXT", maxLength: 36, nullable: true),
                    Folio = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    ProviderInvoiceId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Message = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntentosDeTimbrado", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IntentosDeTimbrado_BorradoresFactura_DraftInvoiceRecordId",
                        column: x => x.DraftInvoiceRecordId,
                        principalTable: "BorradoresFactura",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IntentosDeTimbrado_DraftInvoiceRecordId",
                table: "IntentosDeTimbrado",
                column: "DraftInvoiceRecordId",
                unique: true,
                filter: "\"Status\" IN (0, 3)");

            migrationBuilder.CreateIndex(
                name: "IX_IntentosDeTimbrado_IdempotencyKey",
                table: "IntentosDeTimbrado",
                column: "IdempotencyKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IntentosDeTimbrado");

            migrationBuilder.DropColumn(
                name: "IsStampUncertain",
                table: "BorradoresFactura");
        }
    }
}
