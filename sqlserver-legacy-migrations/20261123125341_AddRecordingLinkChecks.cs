using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddRecordingLinkChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecordingCheckNote",
                table: "Services",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecordingCheckStatus",
                table: "Services",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecordingCheckedAtUtc",
                table: "Services",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecordingCheckNote",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "RecordingCheckStatus",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "RecordingCheckedAtUtc",
                table: "Services");
        }
    }
}
