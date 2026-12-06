using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class UpdateMonthlyThemeBeforeTheHeavenOpen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MonthlyThemes",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ScriptureReferences", "Theme", "UpdatedUtc" },
                values: new object[] { "1 Kings 18:41-46", "Before The Heaven Open", new DateTime(2026, 11, 19, 0, 0, 0, 0, DateTimeKind.Utc) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MonthlyThemes",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ScriptureReferences", "Theme", "UpdatedUtc" },
                values: new object[] { "Psalm 34:1–9", "Praising the God of All Flesh", new DateTime(2026, 10, 9, 0, 0, 0, 0, DateTimeKind.Utc) });
        }
    }
}
