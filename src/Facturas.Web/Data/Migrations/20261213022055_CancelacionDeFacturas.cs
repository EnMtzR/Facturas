using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class CancelacionDeFacturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancelableStatus",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationAcknowledgement",
                table: "FacturasEmitidas",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationMessage",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancellationRequestedAt",
                table: "FacturasEmitidas",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReplacementUuid",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 36,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "FacturasEmitidas",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "StatusCheckedAt",
                table: "FacturasEmitidas",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CancelableStatus",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "CancellationAcknowledgement",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "CancellationMessage",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "CancellationRequestedAt",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "ReplacementUuid",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "StatusCheckedAt",
                table: "FacturasEmitidas");
        }
    }
}
