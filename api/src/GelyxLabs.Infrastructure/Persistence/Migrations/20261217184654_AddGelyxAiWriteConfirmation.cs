using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGelyxAiWriteConfirmation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing rows: the admin assistant must ask for human confirmation before writing.
            migrationBuilder.Sql("UPDATE agent_tools SET requires_confirmation = true WHERE tool_key = 'create_followup_task';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE agent_tools SET requires_confirmation = false WHERE tool_key = 'create_followup_task';");
        }
    }
}
