using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Audio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAudioSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audio");

            migrationBuilder.CreateTable(
                name: "AudioTracks",
                schema: "audio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ResourceKey = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    ContentHash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    VoiceId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ModelId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    NormalizerVersion = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ObjectKey = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    MimeType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DurationSeconds = table.Column<int>(type: "int", nullable: true),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    CharacterCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastAccessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AudioTracks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TtsUsageEvents",
                schema: "audio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TriggerSource = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ResourceKey = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ModelId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    VoiceId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CharacterCount = table.Column<int>(type: "int", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    CacheHit = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TtsUsageEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AudioTracks_ResourceKey_Status",
                schema: "audio",
                table: "AudioTracks",
                columns: new[] { "ResourceKey", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_AudioTracks_DeterministicCacheKey",
                schema: "audio",
                table: "AudioTracks",
                columns: new[] { "ResourceKey", "ContentHash", "VoiceId", "ModelId", "NormalizerVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TtsUsageEvents_CreatedAtUtc",
                schema: "audio",
                table: "TtsUsageEvents",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_TtsUsageEvents_User_Trigger_CacheHit_CreatedAtUtc",
                schema: "audio",
                table: "TtsUsageEvents",
                columns: new[] { "UserId", "TriggerSource", "CacheHit", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AudioTracks",
                schema: "audio");

            migrationBuilder.DropTable(
                name: "TtsUsageEvents",
                schema: "audio");
        }
    }
}
