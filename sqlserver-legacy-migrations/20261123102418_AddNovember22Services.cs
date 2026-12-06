using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddNovember22Services : Migration
    {
        private const string Speaker = "Pastor Dr. Morakinyo Oloyede";

        // The 22 November 2026 services were recorded on Facebook:
        //   videos/3068277213524690 - "first service"
        //   videos/1210608141292211 - "Second service"
        //   videos/1003159655586706 - "second service" (a second upload of the same service)
        // The church's own titles are kept, with the date added so the archive stays unambiguous.
        // The ThumbnailUrl values are poster frames saved under wwwroot/images/messages.
        // Only rows that are missing are inserted, so this is safe to re-run.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($@"
IF NOT EXISTS (SELECT 1 FROM [Speakers] WHERE [Name] = N'{Speaker}')
    INSERT INTO [Speakers] ([Name], [Biography])
    VALUES (N'{Speaker}', N'Pastor-in-Charge of Zone, RCCG Jesus Covenant, The Hall of Miracles, Bodija, Ibadan.');

DECLARE @speaker int = (SELECT TOP 1 [Id] FROM [Speakers] WHERE [Name] = N'{Speaker}' ORDER BY [Id]);

IF NOT EXISTS (SELECT 1 FROM [Services] WHERE [Title] = N'First service (22 November 2026)' AND [StartsAtUtc] = '2026-11-22T07:00:00')
    INSERT INTO [Services] ([Title], [StartsAtUtc], [SpeakerId], [IsPublished], [IsLive], [AudioOnly], [FacebookRecordingUrl], [ThumbnailUrl])
    VALUES (N'First service (22 November 2026)', '2026-11-22T07:00:00', @speaker, 1, 0, 0, N'https://www.facebook.com/RCCGJCIbadan/videos/3068277213524690/', N'/images/messages/22-november-2026-first-service.jpg');

IF NOT EXISTS (SELECT 1 FROM [Services] WHERE [Title] = N'Second service (22 November 2026)' AND [StartsAtUtc] = '2026-11-22T08:50:00')
    INSERT INTO [Services] ([Title], [StartsAtUtc], [SpeakerId], [IsPublished], [IsLive], [AudioOnly], [FacebookRecordingUrl], [ThumbnailUrl])
    VALUES (N'Second service (22 November 2026)', '2026-11-22T08:50:00', @speaker, 1, 0, 0, N'https://www.facebook.com/RCCGJCIbadan/videos/1210608141292211/', N'/images/messages/22-november-2026-second-service.jpg');

IF NOT EXISTS (SELECT 1 FROM [Services] WHERE [Title] = N'Second service (22 November 2026, part 2)' AND [StartsAtUtc] = '2026-11-22T08:50:00')
    INSERT INTO [Services] ([Title], [StartsAtUtc], [SpeakerId], [IsPublished], [IsLive], [AudioOnly], [FacebookRecordingUrl], [ThumbnailUrl])
    VALUES (N'Second service (22 November 2026, part 2)', '2026-11-22T08:50:00', @speaker, 1, 0, 0, N'https://www.facebook.com/RCCGJCIbadan/videos/1003159655586706/', N'/images/messages/22-november-2026-second-service-part-2.jpg');
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM [Services]
WHERE ([Title] = N'First service (22 November 2026)'                  AND [StartsAtUtc] = '2026-11-22T07:00:00')
   OR ([Title] = N'Second service (22 November 2026)'                 AND [StartsAtUtc] = '2026-11-22T08:50:00')
   OR ([Title] = N'Second service (22 November 2026, part 2)'         AND [StartsAtUtc] = '2026-11-22T08:50:00');
");
        }
    }
}
