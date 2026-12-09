using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class DatosFiscalesDeLaOperacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PaymentConditions",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaymentFormCode",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethodCode",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UsoCfdi",
                table: "FacturasEmitidas",
                type: "TEXT",
                maxLength: 4,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsUsoCfdiChosen",
                table: "BorradoresFactura",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PaymentConditions",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaymentFormCode",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethodCode",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "UsoCfdi",
                table: "BorradoresFactura",
                type: "TEXT",
                maxLength: 4,
                nullable: false,
                defaultValue: "");

            // Las filas existentes se emitieron con los valores fijos del adaptador anterior. El
            // uso de CFDI se toma del Cliente del borrador; si no tiene, queda «G03».
            migrationBuilder.Sql("UPDATE \"BorradoresFactura\" SET \"PaymentFormCode\" = '01', \"PaymentMethodCode\" = 'PUE';");
            migrationBuilder.Sql("""
                UPDATE "BorradoresFactura"
                SET "UsoCfdi" = COALESCE(
                    (SELECT "UsoCfdi" FROM "Clientes" WHERE "Clientes"."Id" = "BorradoresFactura"."ClienteId"),
                    'G03')
                WHERE "UsoCfdi" = '';
                """);

            migrationBuilder.Sql("UPDATE \"FacturasEmitidas\" SET \"PaymentFormCode\" = '01', \"PaymentMethodCode\" = 'PUE';");
            migrationBuilder.Sql("""
                UPDATE "FacturasEmitidas"
                SET "UsoCfdi" = COALESCE(
                    (SELECT "UsoCfdi" FROM "Clientes" WHERE "Clientes"."Id" = "FacturasEmitidas"."ClienteId"),
                    'G03')
                WHERE "UsoCfdi" = '';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaymentConditions",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "PaymentFormCode",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "PaymentMethodCode",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "UsoCfdi",
                table: "FacturasEmitidas");

            migrationBuilder.DropColumn(
                name: "IsUsoCfdiChosen",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "PaymentConditions",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "PaymentFormCode",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "PaymentMethodCode",
                table: "BorradoresFactura");

            migrationBuilder.DropColumn(
                name: "UsoCfdi",
                table: "BorradoresFactura");
        }
    }
}
