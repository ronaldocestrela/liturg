using System;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Assistant.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialAssistantKnowledge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "assistant");

            migrationBuilder.CreateTable(
                name: "KnowledgeChunks",
                schema: "assistant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ChunkKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CorpusVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CanonicalReference = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NormalizedContent = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EmbeddingModel = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Embedding = table.Column<SqlVector<float>>(type: "vector(1536)", nullable: false),
                    ParagraphNumber = table.Column<int>(type: "int", nullable: true),
                    PartTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    SectionTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ChapterTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ArticleTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Testament = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    BookName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    BookAbbreviation = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    BookOrder = table.Column<int>(type: "int", nullable: true),
                    Chapter = table.Column<int>(type: "int", nullable: true),
                    VerseStart = table.Column<int>(type: "int", nullable: true),
                    VerseEnd = table.Column<int>(type: "int", nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KnowledgeChunks", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeChunks_BibleLookup",
                schema: "assistant",
                table: "KnowledgeChunks",
                columns: new[] { "SourceType", "BookAbbreviation", "Chapter", "VerseStart", "VerseEnd" });

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeChunks_CatechismLookup",
                schema: "assistant",
                table: "KnowledgeChunks",
                columns: new[] { "SourceType", "ParagraphNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeChunks_EmbeddingModel",
                schema: "assistant",
                table: "KnowledgeChunks",
                columns: new[] { "EmbeddingModel", "SourceType", "CorpusVersion" });

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeChunks_UniqueKey",
                schema: "assistant",
                table: "KnowledgeChunks",
                columns: new[] { "SourceType", "CorpusVersion", "ChunkKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KnowledgeChunks",
                schema: "assistant");
        }
    }
}
