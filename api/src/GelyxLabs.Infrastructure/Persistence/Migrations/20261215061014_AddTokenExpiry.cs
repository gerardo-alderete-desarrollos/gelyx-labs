using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTokenExpiry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "token_expires_at",
                schema: "public",
                table: "project_intakes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rejected_at",
                schema: "public",
                table: "final_quotes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                schema: "public",
                table: "final_quotes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "token_expires_at",
                schema: "public",
                table: "final_quotes",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "token_expires_at",
                schema: "public",
                table: "project_intakes");

            migrationBuilder.DropColumn(
                name: "rejected_at",
                schema: "public",
                table: "final_quotes");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                schema: "public",
                table: "final_quotes");

            migrationBuilder.DropColumn(
                name: "token_expires_at",
                schema: "public",
                table: "final_quotes");
        }
    }
}
