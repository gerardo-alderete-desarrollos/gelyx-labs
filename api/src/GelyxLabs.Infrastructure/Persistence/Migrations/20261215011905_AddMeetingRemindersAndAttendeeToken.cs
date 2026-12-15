using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMeetingRemindersAndAttendeeToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "attendee_token",
                schema: "public",
                table: "meetings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "meeting_reminders",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    meeting_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    send_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meeting_reminders", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_meetings_attendee_token",
                schema: "public",
                table: "meetings",
                column: "attendee_token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_meeting_reminders_meeting_id",
                schema: "public",
                table: "meeting_reminders",
                column: "meeting_id");

            migrationBuilder.CreateIndex(
                name: "ix_meeting_reminders_status_send_at",
                schema: "public",
                table: "meeting_reminders",
                columns: new[] { "status", "send_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "meeting_reminders",
                schema: "public");

            migrationBuilder.DropIndex(
                name: "ix_meetings_attendee_token",
                schema: "public",
                table: "meetings");

            migrationBuilder.DropColumn(
                name: "attendee_token",
                schema: "public",
                table: "meetings");
        }
    }
}
