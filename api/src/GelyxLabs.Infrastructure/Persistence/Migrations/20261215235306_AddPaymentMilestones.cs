using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentMilestones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "milestone_id",
                schema: "public",
                table: "payment_receipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "payment_milestones",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    final_quote_id = table.Column<Guid>(type: "uuid", nullable: true),
                    concept = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    percentage = table.Column<decimal>(type: "numeric(8,4)", precision: 8, scale: 4, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    trigger_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    trigger_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    waived_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment_milestones", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_payment_receipts_milestone_id",
                schema: "public",
                table: "payment_receipts",
                column: "milestone_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_milestones_client_project_id",
                schema: "public",
                table: "payment_milestones",
                column: "client_project_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_milestones_final_quote_id",
                schema: "public",
                table: "payment_milestones",
                column: "final_quote_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "payment_milestones",
                schema: "public");

            migrationBuilder.DropIndex(
                name: "ix_payment_receipts_milestone_id",
                schema: "public",
                table: "payment_receipts");

            migrationBuilder.DropColumn(
                name: "milestone_id",
                schema: "public",
                table: "payment_receipts");
        }
    }
}
