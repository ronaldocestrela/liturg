using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Bible.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialBibleCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "bible");

            migrationBuilder.CreateTable(
                name: "BibleBooks",
                schema: "bible",
                columns: table => new
                {
                    Order = table.Column<int>(type: "int", nullable: false),
                    Abbreviation = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CanonicalName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Testament = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IsDeuterocanonical = table.Column<bool>(type: "bit", nullable: false),
                    ChapterCount = table.Column<int>(type: "int", nullable: false),
                    VerseCount = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BibleBooks", x => x.Order);
                });

            migrationBuilder.CreateTable(
                name: "BibleChapters",
                schema: "bible",
                columns: table => new
                {
                    CanonicalIndex = table.Column<int>(type: "int", nullable: false),
                    BookOrder = table.Column<int>(type: "int", nullable: false),
                    BookAbbreviation = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    BookName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ChapterNumber = table.Column<int>(type: "int", nullable: false),
                    VerseCount = table.Column<int>(type: "int", nullable: false),
                    CorpusVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TranslationName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    VersesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BibleChapters", x => x.CanonicalIndex);
                    table.ForeignKey(
                        name: "FK_BibleChapters_BibleBooks_BookOrder",
                        column: x => x.BookOrder,
                        principalSchema: "bible",
                        principalTable: "BibleBooks",
                        principalColumn: "Order",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BibleBooks_Abbreviation",
                schema: "bible",
                table: "BibleBooks",
                column: "Abbreviation",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BibleChapters_BookAbbreviation_ChapterNumber",
                schema: "bible",
                table: "BibleChapters",
                columns: new[] { "BookAbbreviation", "ChapterNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BibleChapters_BookOrder_ChapterNumber",
                schema: "bible",
                table: "BibleChapters",
                columns: new[] { "BookOrder", "ChapterNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BibleChapters",
                schema: "bible");

            migrationBuilder.DropTable(
                name: "BibleBooks",
                schema: "bible");
        }
    }
}
