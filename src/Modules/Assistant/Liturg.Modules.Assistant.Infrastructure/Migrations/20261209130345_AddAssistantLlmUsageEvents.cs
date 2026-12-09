using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Assistant.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAssistantLlmUsageEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LlmUsageEvents",
                schema: "assistant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ChatModel = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    EmbeddingModel = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    InputTokens = table.Column<int>(type: "int", nullable: false),
                    OutputTokens = table.Column<int>(type: "int", nullable: false),
                    EmbeddingTokens = table.Column<int>(type: "int", nullable: false),
                    TotalTokens = table.Column<int>(type: "int", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    RetrievalMs = table.Column<double>(type: "float", nullable: false),
                    TtftMs = table.Column<double>(type: "float", nullable: true),
                    TotalMs = table.Column<double>(type: "float", nullable: false),
                    HitsCount = table.Column<int>(type: "int", nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AnomalyFlags = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmUsageEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageEvents_OccurredAtUtc",
                schema: "assistant",
                table: "LlmUsageEvents",
                column: "OccurredAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageEvents_Outcome_OccurredAtUtc",
                schema: "assistant",
                table: "LlmUsageEvents",
                columns: new[] { "Outcome", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageEvents_UserId_OccurredAtUtc",
                schema: "assistant",
                table: "LlmUsageEvents",
                columns: new[] { "UserId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LlmUsageEvents",
                schema: "assistant");
        }
    }
}
