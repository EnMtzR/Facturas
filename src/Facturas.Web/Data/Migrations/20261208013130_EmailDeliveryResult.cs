using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class EmailDeliveryResult : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EmailFailureReason",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmailRecipient",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EmailSentAt",
                table: "FacturasEmitidas",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmailStatus",
                table: "FacturasEmitidas",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmailFailureReason",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "EmailRecipient",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "EmailSentAt",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "EmailStatus",
                table: "FacturasEmitidas");
        }
    }
}
