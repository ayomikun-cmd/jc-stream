using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class SetPastoralMessagePostDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The dates shown on the Messages page are WAT calendar dates.
            // UTC is one hour earlier in October, so each midnight WAT is 23:00 UTC the prior day.
            migrationBuilder.Sql("""
                UPDATE [PastoralMessages]
                SET [PostedAtUtc] = CASE [Title]
                    WHEN N'Guided by His instruction' THEN '2026-10-05T23:00:00'
                    WHEN N'Freedom from every snare' THEN '2026-10-06T23:00:00'
                    WHEN N'Healing and restoration' THEN '2026-10-07T23:00:00'
                END
                WHERE [Title] IN (
                    N'Guided by His instruction',
                    N'Freedom from every snare',
                    N'Healing and restoration');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep the church's publication dates when rolling back code.
        }
    }
}
