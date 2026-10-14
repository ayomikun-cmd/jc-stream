using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddEventImagesAndSeedHourOfMercy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageAltText",
                table: "EventAnnouncements",
                type: "nvarchar(240)",
                maxLength: 240,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagePath",
                table: "EventAnnouncements",
                type: "nvarchar(240)",
                maxLength: 240,
                nullable: true);

            migrationBuilder.Sql("""
                IF NOT EXISTS (
                    SELECT 1 FROM [EventAnnouncements]
                    WHERE [Title] = N'October Hour of Mercy: Praising the God of All Flesh'
                      AND [StartsAtUtc] = '2026-10-17T07:00:00')
                BEGIN
                    INSERT INTO [EventAnnouncements]
                        ([Title], [Summary], [Details], [Location], [MoreInfoUrl], [ImagePath], [ImageAltText], [StartsAtUtc], [EndsAtUtc], [IsPublished], [CreatedUtc])
                    VALUES
                        (N'October Hour of Mercy: Praising the God of All Flesh',
                         N'Theme: Praising the God of All Flesh (Psalm 34:1–8).',
                         N'Ministering: Pastor Dr. Morakinyo Oloyede.',
                         N'28 Osuntokun Avenue, Bodija, Ibadan',
                         NULL,
                         N'/images/hour-of-mercy-october-2026.jpg',
                         N'Flyer for the October Hour of Mercy on Saturday, 17 October 2026, 8:00–9:30 am, themed Praising the God of All Flesh from Psalm 34:1–8.',
                         '2026-10-17T07:00:00',
                         '2026-10-17T08:30:00',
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
                WHERE [Title] = N'October Hour of Mercy: Praising the God of All Flesh'
                  AND [StartsAtUtc] = '2026-10-17T07:00:00';
                """);
            migrationBuilder.DropColumn(
                name: "ImageAltText",
                table: "EventAnnouncements");

            migrationBuilder.DropColumn(
                name: "ImagePath",
                table: "EventAnnouncements");
        }
    }
}
