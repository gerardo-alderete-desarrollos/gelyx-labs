using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "billing_profiles",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    legal_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    tax_regime = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    cfdi_use = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_billing_profiles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "invoices",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    series = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    folio = table.Column<int>(type: "integer", nullable: false),
                    uuid = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    receiver_rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    receiver_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    receiver_tax_regime = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    receiver_postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    cfdi_use = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    payment_form = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    payment_method = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    tax = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    retention_isr = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    retention_iva = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    items_json = table.Column<string>(type: "text", nullable: false),
                    conditions = table.Column<string>(type: "text", nullable: true),
                    xml_content = table.Column<string>(type: "text", nullable: true),
                    pac_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    pac_response_json = table.Column<string>(type: "text", nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    cancel_reason = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    stamped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoices", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_billing_profiles_lead_id",
                schema: "public",
                table: "billing_profiles",
                column: "lead_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoices_client_project_id",
                schema: "public",
                table: "invoices",
                column: "client_project_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_payment_receipt_id",
                schema: "public",
                table: "invoices",
                column: "payment_receipt_id",
                unique: true,
                filter: "payment_receipt_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_series_folio",
                schema: "public",
                table: "invoices",
                columns: new[] { "series", "folio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoices_uuid",
                schema: "public",
                table: "invoices",
                column: "uuid");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "billing_profiles",
                schema: "public");

            migrationBuilder.DropTable(
                name: "invoices",
                schema: "public");
        }
    }
}
