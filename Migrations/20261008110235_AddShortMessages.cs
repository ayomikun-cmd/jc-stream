using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddShortMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PastoralMessages",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    ScriptureReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ScriptureText = table.Column<string>(type: "nvarchar(2500)", maxLength: 2500, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", maxLength: 6000, nullable: false),
                    PostedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PastoralMessages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PastoralMessages_IsPublished_PostedAtUtc",
                table: "PastoralMessages",
                columns: new[] { "IsPublished", "PostedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PastoralMessages");
        }
    }
}
