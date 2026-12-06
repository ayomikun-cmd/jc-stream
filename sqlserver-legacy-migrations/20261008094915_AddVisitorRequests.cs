using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddVisitorRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VisitorRequests",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsFirstTime = table.Column<bool>(type: "bit", nullable: false),
                    GaveLifeToChrist = table.Column<bool>(type: "bit", nullable: false),
                    WantsToJoin = table.Column<bool>(type: "bit", nullable: false),
                    HasPrayerRequest = table.Column<bool>(type: "bit", nullable: false),
                    WantsCounselling = table.Column<bool>(type: "bit", nullable: false),
                    NeedsWelfareSupport = table.Column<bool>(type: "bit", nullable: false),
                    WantsMembershipInformation = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VisitorRequests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VisitorRequests_Status_CreatedUtc",
                table: "VisitorRequests",
                columns: new[] { "Status", "CreatedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VisitorRequests");
        }
    }
}
