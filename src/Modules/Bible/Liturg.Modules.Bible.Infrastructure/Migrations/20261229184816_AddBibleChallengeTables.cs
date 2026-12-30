using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Bible.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBibleChallengeTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BibleChallengeCycles",
                schema: "bible",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TargetEndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CurrentScheduleVersion = table.Column<int>(type: "int", nullable: false),
                    RecalculationCount = table.Column<int>(type: "int", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ArchivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BibleChallengeCycles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BibleChallengeScheduleDays",
                schema: "bible",
                columns: table => new
                {
                    CycleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DayNumber = table.Column<int>(type: "int", nullable: false),
                    ScheduledDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ChapterIndicesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TotalVerses = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BibleChallengeScheduleDays", x => new { x.CycleId, x.DayNumber });
                    table.ForeignKey(
                        name: "FK_BibleChallengeScheduleDays_BibleChallengeCycles_CycleId",
                        column: x => x.CycleId,
                        principalSchema: "bible",
                        principalTable: "BibleChallengeCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BibleChapterCompletions",
                schema: "bible",
                columns: table => new
                {
                    CycleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CanonicalChapterIndex = table.Column<int>(type: "int", nullable: false),
                    CompletedOnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BibleChapterCompletions", x => new { x.CycleId, x.CanonicalChapterIndex });
                    table.ForeignKey(
                        name: "FK_BibleChapterCompletions_BibleChallengeCycles_CycleId",
                        column: x => x.CycleId,
                        principalSchema: "bible",
                        principalTable: "BibleChallengeCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BibleChapterCompletions_BibleChapters_CanonicalChapterIndex",
                        column: x => x.CanonicalChapterIndex,
                        principalSchema: "bible",
                        principalTable: "BibleChapters",
                        principalColumn: "CanonicalIndex",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BibleChallengeCycles_UserId_StartedAtUtc",
                schema: "bible",
                table: "BibleChallengeCycles",
                columns: new[] { "UserId", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_BibleChallengeCycles_UserId_Active",
                schema: "bible",
                table: "BibleChallengeCycles",
                column: "UserId",
                unique: true,
                filter: "[Status] = N'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_BibleChallengeScheduleDays_CycleId_ScheduledDate",
                schema: "bible",
                table: "BibleChallengeScheduleDays",
                columns: new[] { "CycleId", "ScheduledDate" });

            migrationBuilder.CreateIndex(
                name: "IX_BibleChapterCompletions_CanonicalChapterIndex",
                schema: "bible",
                table: "BibleChapterCompletions",
                column: "CanonicalChapterIndex");

            migrationBuilder.CreateIndex(
                name: "IX_BibleChapterCompletions_CycleId_CompletedOnDate",
                schema: "bible",
                table: "BibleChapterCompletions",
                columns: new[] { "CycleId", "CompletedOnDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BibleChallengeScheduleDays",
                schema: "bible");

            migrationBuilder.DropTable(
                name: "BibleChapterCompletions",
                schema: "bible");

            migrationBuilder.DropTable(
                name: "BibleChallengeCycles",
                schema: "bible");
        }
    }
}
