using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Rosary.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialRosary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "rosary");

            migrationBuilder.CreateTable(
                name: "SchemaVersion",
                schema: "rosary",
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
                schema: "rosary",
                table: "SchemaVersion",
                column: "Id",
                value: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SchemaVersion",
                schema: "rosary");
        }
    }
}
