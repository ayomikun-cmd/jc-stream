using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AttachNovemberRecordingVideos : Migration
    {
        // The November services were recorded to audio only. These are the public Facebook live
        // permalinks for the same services, confirmed by their publish times (WAT):
        //   8 Nov 08:19 - SECOND SUNDAY OF NOVEMBER (the 08:00 service)
        //   15 Nov 08:08 - Family weekend (1st service)
        //   15 Nov 09:56 - Family weekend (2nd service)
        // The ThumbnailUrl values are poster frames saved under wwwroot/images/messages.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [Services]
SET [FacebookRecordingUrl] = N'https://www.facebook.com/RCCGJCIbadan/videos/1670284314769814/',
    [ThumbnailUrl] = N'/images/messages/second-sunday-november-2026.jpg'
WHERE [Title] = N'SECOND SUNDAY OF NOVEMBER'
  AND [StartsAtUtc] = '2026-11-08T07:00:00'
  AND [FacebookRecordingUrl] IS NULL;

UPDATE [Services]
SET [FacebookRecordingUrl] = N'https://www.facebook.com/RCCGJCIbadan/videos/1506129701484323/',
    [ThumbnailUrl] = N'/images/messages/family-weekend-1st-service-2026.jpg'
WHERE [Title] = N'Family weekend (1st service)'
  AND [StartsAtUtc] = '2026-11-15T07:00:00'
  AND [FacebookRecordingUrl] IS NULL;

UPDATE [Services]
SET [FacebookRecordingUrl] = N'https://www.facebook.com/RCCGJCIbadan/videos/1455909480058665/',
    [ThumbnailUrl] = N'/images/messages/family-weekend-2nd-service-2026.jpg'
WHERE [Title] = N'Family weekend (2nd service)'
  AND [StartsAtUtc] = '2026-11-15T08:50:00'
  AND [FacebookRecordingUrl] IS NULL;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [Services]
SET [FacebookRecordingUrl] = NULL,
    [ThumbnailUrl] = NULL
WHERE ([Title] = N'SECOND SUNDAY OF NOVEMBER'      AND [StartsAtUtc] = '2026-11-08T07:00:00')
   OR ([Title] = N'Family weekend (1st service)'  AND [StartsAtUtc] = '2026-11-15T07:00:00')
   OR ([Title] = N'Family weekend (2nd service)'  AND [StartsAtUtc] = '2026-11-15T08:50:00');
");
        }
    }
}
