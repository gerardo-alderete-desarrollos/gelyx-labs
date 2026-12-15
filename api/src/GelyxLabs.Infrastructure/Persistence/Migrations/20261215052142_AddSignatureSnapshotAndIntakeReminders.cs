using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSignatureSnapshotAndIntakeReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "document_snapshot",
                schema: "public",
                table: "quote_signatures",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_reminder_at",
                schema: "public",
                table: "project_intakes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "reminder_count",
                schema: "public",
                table: "project_intakes",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "document_snapshot",
                schema: "public",
                table: "quote_signatures");

            migrationBuilder.DropColumn(
                name: "last_reminder_at",
                schema: "public",
                table: "project_intakes");

            migrationBuilder.DropColumn(
                name: "reminder_count",
                schema: "public",
                table: "project_intakes");
        }
    }
}
