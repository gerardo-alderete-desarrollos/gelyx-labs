using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFolios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE SEQUENCE IF NOT EXISTS client_project_folio_seq;");
            migrationBuilder.Sql("CREATE SEQUENCE IF NOT EXISTS final_quote_folio_seq;");

            migrationBuilder.AddColumn<string>(
                name: "folio",
                schema: "public",
                table: "final_quotes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "folio",
                schema: "public",
                table: "client_projects",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS client_project_folio_seq;");
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS final_quote_folio_seq;");

            migrationBuilder.DropColumn(
                name: "folio",
                schema: "public",
                table: "final_quotes");

            migrationBuilder.DropColumn(
                name: "folio",
                schema: "public",
                table: "client_projects");
        }
    }
}
