using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGelyxAiPublicChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "public_token",
                schema: "public",
                table: "ai_conversations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_ai_conversations_public_token",
                schema: "public",
                table: "ai_conversations",
                column: "public_token",
                unique: true,
                filter: "public_token IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_ai_conversations_public_token",
                schema: "public",
                table: "ai_conversations");

            migrationBuilder.DropColumn(
                name: "public_token",
                schema: "public",
                table: "ai_conversations");
        }
    }
}
