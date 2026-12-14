using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeadQuoteAndResponse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "quote_json",
                schema: "public",
                table: "leads",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "quote_total",
                schema: "public",
                table: "leads",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "response_body",
                schema: "public",
                table: "leads",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "response_subject",
                schema: "public",
                table: "leads",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "quote_json",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "quote_total",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "response_body",
                schema: "public",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "response_subject",
                schema: "public",
                table: "leads");
        }
    }
}
