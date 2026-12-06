using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <summary>
    /// /Services/Details/11 ("Family Weekend", 15 Nov) repeats the recording that the
    /// 15 Nov second service already publishes, so it is hidden from the site. The record is
    /// kept and only IsPublished is cleared, so it can be restored from the admin list.
    /// The EXISTS guard makes this a no-op wherever the duplicate is absent, and it refuses to
    /// hide the only published row carrying the link.
    /// </summary>
    public partial class UnpublishDuplicateFamilyWeekendService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [Services]
SET [IsPublished] = 0
WHERE [IsPublished] = 1
  AND [Title] = N'Family Weekend'
  AND ([FacebookRecordingUrl] LIKE N'%1455909480058665%' OR [VideoRecordingUrl] LIKE N'%1455909480058665%')
  AND EXISTS (
      SELECT 1 FROM [Services] AS [keeper]
      WHERE [keeper].[Id] <> [Services].[Id]
        AND [keeper].[IsPublished] = 1
        AND ([keeper].[FacebookRecordingUrl] LIKE N'%1455909480058665%'
             OR [keeper].[VideoRecordingUrl] LIKE N'%1455909480058665%'));
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [Services]
SET [IsPublished] = 1
WHERE [Title] = N'Family Weekend'
  AND ([FacebookRecordingUrl] LIKE N'%1455909480058665%' OR [VideoRecordingUrl] LIKE N'%1455909480058665%');
");
        }
    }
}
