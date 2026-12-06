using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddNovember2026Series : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // November 2026 series. The services of 8 and 15 November were inserted
            // before the series existed, so they are linked here by title and date.
            // Only rows that are still unlinked are touched, so this is safe to re-run.
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [Series] WHERE [Title] = N'Before The Heaven Open')
    INSERT INTO [Series] ([Title], [Description])
    VALUES (N'Before The Heaven Open', N'November 2026 series at RCCG Jesus Covenant. Theme: Before The Heaven Open (1 Kings 18:41-46).');

DECLARE @series int = (SELECT TOP 1 [Id] FROM [Series] WHERE [Title] = N'Before The Heaven Open' ORDER BY [Id]);

UPDATE [Services]
SET [SeriesId] = @series
WHERE [SeriesId] IS NULL
  AND (([Title] = N'SECOND SUNDAY OF NOVEMBER'         AND [StartsAtUtc] = '2026-11-08T07:00:00')
    OR ([Title] = N'Family weekend (1st service)'     AND [StartsAtUtc] = '2026-11-15T07:00:00')
    OR ([Title] = N'Family weekend (2nd service)'     AND [StartsAtUtc] = '2026-11-15T08:50:00'));
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [Services]
SET [SeriesId] = NULL
WHERE [SeriesId] = (SELECT TOP 1 [Id] FROM [Series] WHERE [Title] = N'Before The Heaven Open' ORDER BY [Id]);

DELETE FROM [Series] WHERE [Title] = N'Before The Heaven Open';
");
        }
    }
}
