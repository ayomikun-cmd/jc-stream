using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class CleanMalformedFacebookRecordingUrl : Migration
    {
        // One recording link was saved with its Facebook caption appended ("…/share/v/1ECB3w3hby/ 2nd
        // Service"), so the embed asked Facebook for a URL that does not exist. The share link resolves to
        // the same live recording as the Family weekend (2nd service) entry, so it is replaced with the
        // canonical permalink. Matched on the value itself, never on an id, so it is safe on any database.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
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
SET [FacebookRecordingUrl] = N'https://www.facebook.com/share/v/1ECB3w3hby/ 2nd Service'
WHERE [FacebookRecordingUrl] = N'https://www.facebook.com/RCCGJCIbadan/videos/1455909480058665/'
  AND [Title] = N'Family Weekend';
");
        }
    }
}
