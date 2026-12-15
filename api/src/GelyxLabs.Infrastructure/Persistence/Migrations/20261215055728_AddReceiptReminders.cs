using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReceiptReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_receipt_reminder_at",
                schema: "public",
                table: "final_quotes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "receipt_reminder_count",
                schema: "public",
                table: "final_quotes",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_receipt_reminder_at",
                schema: "public",
                table: "final_quotes");

            migrationBuilder.DropColumn(
                name: "receipt_reminder_count",
                schema: "public",
                table: "final_quotes");
        }
    }
}
