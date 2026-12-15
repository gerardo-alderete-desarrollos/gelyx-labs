using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdvisorUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                schema: "public",
                table: "advisors",
                type: "uuid",
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "public",
                table: "advisors",
                keyColumn: "id",
                keyValue: new Guid("7a1f0c96-2f4b-4a63-9d0e-3c5b8f2a1e01"),
                column: "user_id",
                value: null);

            migrationBuilder.CreateIndex(
                name: "ix_advisors_user_id",
                schema: "public",
                table: "advisors",
                column: "user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_advisors_user_id",
                schema: "public",
                table: "advisors");

            migrationBuilder.DropColumn(
                name: "user_id",
                schema: "public",
                table: "advisors");
        }
    }
}
