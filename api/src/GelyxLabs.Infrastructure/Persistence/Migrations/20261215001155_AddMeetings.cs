using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMeetings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "advisors",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    calendar_id = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_advisors", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "holidays",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_bridge = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_holidays", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "meeting_invitations",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    meeting_type_key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    token = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_used = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meeting_invitations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "meeting_types",
                schema: "public",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    extension_minutes = table.Column<int>(type: "integer", nullable: false),
                    requires_support_plan = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meeting_types", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "meetings",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    meeting_type_key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    advisor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    attendee_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    attendee_email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    attendee_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    google_event_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_meetings", x => x.id);
                });

            migrationBuilder.InsertData(
                schema: "public",
                table: "advisors",
                columns: new[] { "id", "calendar_id", "email", "is_active", "name", "sort_order" },
                values: new object[] { new Guid("7a1f0c96-2f4b-4a63-9d0e-3c5b8f2a1e01"), null, "gelyxlabs@gmail.com", true, "GELYX Labs", 10 });

            migrationBuilder.InsertData(
                schema: "public",
                table: "holidays",
                columns: new[] { "id", "date", "is_bridge", "name" },
                values: new object[,]
                {
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2601"), new DateOnly(2026, 1, 1), false, "Año Nuevo" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2602"), new DateOnly(2026, 2, 2), true, "Día de la Constitución (puente)" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2603"), new DateOnly(2026, 3, 16), true, "Natalicio de Benito Juárez (puente)" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2604"), new DateOnly(2026, 5, 1), false, "Día del Trabajo" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2605"), new DateOnly(2026, 9, 16), false, "Día de la Independencia" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2606"), new DateOnly(2026, 11, 16), true, "Revolución Mexicana (puente)" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2607"), new DateOnly(2026, 12, 25), false, "Navidad" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2701"), new DateOnly(2027, 1, 1), false, "Año Nuevo" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2702"), new DateOnly(2027, 2, 1), true, "Día de la Constitución (puente)" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2703"), new DateOnly(2027, 3, 15), true, "Natalicio de Benito Juárez (puente)" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2704"), new DateOnly(2027, 5, 1), false, "Día del Trabajo" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2705"), new DateOnly(2027, 9, 16), false, "Día de la Independencia" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2706"), new DateOnly(2027, 11, 15), true, "Revolución Mexicana (puente)" },
                    { new Guid("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2707"), new DateOnly(2027, 12, 25), false, "Navidad" }
                });

            migrationBuilder.InsertData(
                schema: "public",
                table: "meeting_types",
                columns: new[] { "key", "duration_minutes", "extension_minutes", "is_active", "name", "requires_support_plan", "sort_order" },
                values: new object[,]
                {
                    { "delivery", 60, 0, true, "Entrega de proyecto", false, 30 },
                    { "discovery", 60, 30, true, "Videollamada inicial", false, 10 },
                    { "first_review", 45, 0, true, "Primera revisión", false, 20 },
                    { "support_report", 30, 0, true, "Reporte mensual de soporte", true, 40 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_holidays_date",
                schema: "public",
                table: "holidays",
                column: "date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_meeting_invitations_lead_id",
                schema: "public",
                table: "meeting_invitations",
                column: "lead_id");

            migrationBuilder.CreateIndex(
                name: "ix_meeting_invitations_token",
                schema: "public",
                table: "meeting_invitations",
                column: "token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_meetings_lead_id",
                schema: "public",
                table: "meetings",
                column: "lead_id");

            migrationBuilder.CreateIndex(
                name: "ix_meetings_starts_at",
                schema: "public",
                table: "meetings",
                column: "starts_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "advisors",
                schema: "public");

            migrationBuilder.DropTable(
                name: "holidays",
                schema: "public");

            migrationBuilder.DropTable(
                name: "meeting_invitations",
                schema: "public");

            migrationBuilder.DropTable(
                name: "meeting_types",
                schema: "public");

            migrationBuilder.DropTable(
                name: "meetings",
                schema: "public");
        }
    }
}
