using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class RepairMalformedVideoRecordingUrl : Migration
    {
        // The same corrupted link also sits in the older single-link column, which is what the message page
        // falls back to when the per-platform fields are empty. Both columns are repaired on the value
        // itself, so this is safe on any database and a no-op where the value is already clean.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [Services]
SET [VideoRecordingUrl] = N'https://www.facebook.com/RCCGJCIbadan/videos/1455909480058665/'
WHERE [VideoRecordingUrl] LIKE N'%1ECB3w3hby%';

UPDATE [Services]
SET [FacebookRecordingUrl] = N'https://www.facebook.com/RCCGJCIbadan/videos/1455909480058665/'
WHERE [FacebookRecordingUrl] LIKE N'%1ECB3w3hby%';
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [Services]
SET [VideoRecordingUrl] = NULL
WHERE [VideoRecordingUrl] = N'https://www.facebook.com/RCCGJCIbadan/videos/1455909480058665/'
  AND [Title] = N'Family Weekend';
");
        }
    }
}
