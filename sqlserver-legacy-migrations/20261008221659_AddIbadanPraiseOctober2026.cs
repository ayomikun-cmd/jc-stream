using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddIbadanPraiseOctober2026 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The supplied date omitted its month. October is inferred from the
            // October programme context and the fact that 25 October 2026 is Sunday.
            migrationBuilder.Sql("""
                IF NOT EXISTS (
                    SELECT 1 FROM [EventAnnouncements]
                    WHERE [Title] = N'IBADAN PRAISE: Praising your way into Signs and Wonders'
                      AND [StartsAtUtc] = '2026-10-25T08:00:00')
                BEGIN
                    INSERT INTO [EventAnnouncements]
                        ([Title], [Summary], [Details], [Location], [MoreInfoUrl], [ImagePath], [ImageAltText], [StartsAtUtc], [EndsAtUtc], [IsPublished], [CreatedUtc])
                    VALUES
                        (N'IBADAN PRAISE: Praising your way into Signs and Wonders',
                         N'A bi-monthly programme of praise. Theme: “Praising your way into Signs and Wonders” (John 11:25–32).',
                         N'Come and experience the power of praise as we jointly lift our voices to our Maker with thankful hearts for signs and wonders. Don’t come alone; invite others. God bless you.',
                         N'Church Auditorium, RCCG Jesus Covenant, Bodija, Ibadan',
                         NULL,
                         NULL,
                         NULL,
                         '2026-10-25T08:00:00',
                         NULL,
                         1,
                         SYSUTCDATETIME());
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM [EventAnnouncements]
                WHERE [Title] = N'IBADAN PRAISE: Praising your way into Signs and Wonders'
                  AND [StartsAtUtc] = '2026-10-25T08:00:00';
                """);
        }
    }
}
