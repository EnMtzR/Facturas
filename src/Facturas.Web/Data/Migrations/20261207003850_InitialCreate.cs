using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Facturas.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Emisores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Rfc = table.Column<string>(type: "TEXT", maxLength: 13, nullable: false),
                    RazonSocial = table.Column<string>(type: "TEXT", maxLength: 254, nullable: false),
                    RegimenFiscal = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    CodigoPostalExpedicion = table.Column<string>(type: "TEXT", maxLength: 5, nullable: false),
                    Serie = table.Column<string>(type: "TEXT", maxLength: 25, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Emisores", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Emisores");
        }
    }
}
