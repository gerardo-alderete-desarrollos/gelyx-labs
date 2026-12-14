using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "meeting_at",
                schema: "public",
                table: "leads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "meeting_requested",
                schema: "public",
                table: "leads",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "meeting_status",
                schema: "public",
                table: "leads",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "preferred_contact",
                schema: "public",
                table: "leads",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "project_type",
                schema: "public",
                table: "leads",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source",
                schema: "public",
                table: "leads",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "timeline",
                schema: "public",
                table: "leads",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_leads_created_at",
                schema: "public",
                table: "leads",
                column: "created_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_leads_created_at",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "meeting_at",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "meeting_requested",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "meeting_status",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "preferred_contact",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "project_type",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "source",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "timeline",
                schema: "public",
                table: "leads");
        }
    }
}
