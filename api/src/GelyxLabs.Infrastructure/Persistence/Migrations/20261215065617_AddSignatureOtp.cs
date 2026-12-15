using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GelyxLabs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSignatureOtp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "otp_attempts",
                schema: "public",
                table: "final_quotes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "otp_expires_at",
                schema: "public",
                table: "final_quotes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "otp_hash",
                schema: "public",
                table: "final_quotes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "otp_attempts",
                schema: "public",
                table: "final_quotes");

            migrationBuilder.DropColumn(
                name: "otp_expires_at",
                schema: "public",
                table: "final_quotes");

            migrationBuilder.DropColumn(
                name: "otp_hash",
                schema: "public",
                table: "final_quotes");
        }
    }
}
