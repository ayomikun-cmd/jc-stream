using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddNovember2026Services : Migration
    {
        private const string Speaker = "Pastor Dr. Morakinyo Oloyede";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Recorded services of 8 and 15 November 2026. The MP3 files live in
            // App_Data/recordings/ and are served from /recordings/{file}.
            // Only rows that are missing are inserted, so this is safe to re-run.
            migrationBuilder.Sql($@"
IF NOT EXISTS (SELECT 1 FROM [Speakers] WHERE [Name] = N'{Speaker}')
    INSERT INTO [Speakers] ([Name], [Biography])
    VALUES (N'{Speaker}', N'Pastor-in-Charge of Zone, RCCG Jesus Covenant, The Hall of Miracles, Bodija, Ibadan.');

DECLARE @speaker int = (SELECT TOP 1 [Id] FROM [Speakers] WHERE [Name] = N'{Speaker}' ORDER BY [Id]);

IF NOT EXISTS (SELECT 1 FROM [Services] WHERE [Title] = N'SECOND SUNDAY OF NOVEMBER' AND [StartsAtUtc] = '2026-11-08T07:00:00')
    INSERT INTO [Services] ([Title], [StartsAtUtc], [SpeakerId], [IsPublished], [IsLive], [AudioOnly], [AudioRecordingUrl])
    VALUES (N'SECOND SUNDAY OF NOVEMBER', '2026-11-08T07:00:00', @speaker, 1, 0, 0, N'/recordings/second-sunday-of-november-b0a1db66.mp3');

IF NOT EXISTS (SELECT 1 FROM [Services] WHERE [Title] = N'Family weekend (1st service)' AND [StartsAtUtc] = '2026-11-15T07:00:00')
    INSERT INTO [Services] ([Title], [StartsAtUtc], [SpeakerId], [IsPublished], [IsLive], [AudioOnly], [AudioRecordingUrl])
    VALUES (N'Family weekend (1st service)', '2026-11-15T07:00:00', @speaker, 1, 0, 0, N'/recordings/family-weekend-1st-service-402475d8.mp3');

IF NOT EXISTS (SELECT 1 FROM [Services] WHERE [Title] = N'Family weekend (2nd service)' AND [StartsAtUtc] = '2026-11-15T08:50:00')
    INSERT INTO [Services] ([Title], [StartsAtUtc], [SpeakerId], [IsPublished], [IsLive], [AudioOnly], [AudioRecordingUrl])
    VALUES (N'Family weekend (2nd service)', '2026-11-15T08:50:00', @speaker, 1, 0, 0, N'/recordings/family-weekend-2nd-service-cd695047.mp3');
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM [Services]
WHERE ([Title] = N'SECOND SUNDAY OF NOVEMBER' AND [StartsAtUtc] = '2026-11-08T07:00:00')
   OR ([Title] = N'Family weekend (1st service)' AND [StartsAtUtc] = '2026-11-15T07:00:00')
   OR ([Title] = N'Family weekend (2nd service)' AND [StartsAtUtc] = '2026-11-15T08:50:00');
");
        }
    }
}
