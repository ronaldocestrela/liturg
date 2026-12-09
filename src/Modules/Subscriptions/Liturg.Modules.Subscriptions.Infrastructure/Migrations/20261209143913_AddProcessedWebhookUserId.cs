using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Subscriptions.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProcessedWebhookUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "subscriptions",
                table: "ProcessedWebhookEvents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedWebhookEvents_UserId_ProcessedAtUtc",
                schema: "subscriptions",
                table: "ProcessedWebhookEvents",
                columns: new[] { "UserId", "ProcessedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProcessedWebhookEvents_UserId_ProcessedAtUtc",
                schema: "subscriptions",
                table: "ProcessedWebhookEvents");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "subscriptions",
                table: "ProcessedWebhookEvents");
        }
    }
}
