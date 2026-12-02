using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Prayers.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialPrayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "prayers");

            migrationBuilder.CreateTable(
                name: "SchemaVersion",
                schema: "prayers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchemaVersion", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "prayers",
                table: "SchemaVersion",
                column: "Id",
                value: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SchemaVersion",
                schema: "prayers");
        }
    }
}
