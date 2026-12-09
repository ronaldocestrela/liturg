using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Liturg.Modules.Account.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountOperationalMetadataAndLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAtUtc",
                schema: "account",
                table: "Users",
                type: "datetimeoffset",
                nullable: false,
                defaultValueSql: "SYSDATETIMEOFFSET()");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastLoginAtUtc",
                schema: "account",
                table: "Users",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Role",
                schema: "account",
                table: "Users",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "User");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "account",
                table: "Users",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SuspendedAtUtc",
                schema: "account",
                table: "Users",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuspensionReason",
                schema: "account",
                table: "Users",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedAtUtc",
                schema: "account",
                table: "Users",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Status",
                schema: "account",
                table: "Users",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                schema: "account",
                table: "RefreshTokens",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_CreatedAtUtc",
                schema: "account",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_Status",
                schema: "account",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId",
                schema: "account",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                schema: "account",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LastLoginAtUtc",
                schema: "account",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Role",
                schema: "account",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "account",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SuspendedAtUtc",
                schema: "account",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "SuspensionReason",
                schema: "account",
                table: "Users");
        }
    }
}
