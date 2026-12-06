using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class GalleryAlbumPagesAndMonthlyThemeReferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ScriptureReferences",
                table: "MonthlyThemes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "GalleryPhotos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CoverPhotoId",
                table: "GalleryAlbums",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "GalleryAlbums",
                type: "nvarchar(180)",
                maxLength: 180,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(@"
UPDATE [GalleryAlbums]
SET [Slug] = LOWER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM([Title])), ' ', '-'), '&', 'and'), '''', ''), ':', ''), '.', ''))
    + '-' + CONVERT(varchar(10), CAST(DATEADD(hour, 1, [Date]) AS date), 23)
    + '-' + LOWER(LEFT([Id], 8));

;WITH [PhotoOrder] AS
(
    SELECT [Id], ROW_NUMBER() OVER (PARTITION BY [AlbumId] ORDER BY [Id]) - 1 AS [Position]
    FROM [GalleryPhotos]
)
UPDATE [GalleryPhotos] SET [SortOrder] = [PhotoOrder].[Position]
FROM [GalleryPhotos] INNER JOIN [PhotoOrder] ON [GalleryPhotos].[Id] = [PhotoOrder].[Id];

UPDATE [GalleryAlbums]
SET [CoverPhotoId] = (SELECT TOP (1) [Id] FROM [GalleryPhotos] WHERE [AlbumId] = [GalleryAlbums].[Id] ORDER BY [SortOrder], [Id]);
");

            migrationBuilder.UpdateData(
                table: "MonthlyThemes",
                keyColumn: "Id",
                keyValue: 1,
                column: "ScriptureReferences",
                value: "Psalm 34:1–9");

            migrationBuilder.InsertData(
                table: "PastoralMessages",
                columns: new[] { "Id", "Title", "ScriptureReference", "ScriptureText", "Message", "PostedAtUtc", "IsPublished" },
                values: new object[]
                {
                    "20261010watershealed",
                    "The Lord Heals and Makes All Things New",
                    "2 Kings 2:21–22 KJV",
                    "And he went forth unto the spring of the waters, and cast the salt in there, and said, Thus saith the Lord, I have healed these waters; there shall not be from thence any more death or barren land. So the waters were healed unto this day, according to the saying of Elisha which he spake.",
                    "The blood of Jesus will speak deliverance to your foundation, break every curse, speak sweetness to all facets of your life, and make all things new for you, in the precious Name of Jesus. Amen. Good morning, and stay blessed.",
                    new DateTime(2026, 10, 9, 23, 0, 0, DateTimeKind.Utc),
                    true
                });

            migrationBuilder.CreateIndex(
                name: "IX_GalleryAlbums_Slug",
                table: "GalleryAlbums",
                column: "Slug",
                unique: true);

            migrationBuilder.InsertData(
                table: "GalleryAlbums",
                columns: new[] { "Id", "Title", "Slug", "Description", "CoverPhotoId", "Date", "Published" },
                values: new object[]
                {
                    "first-sunday-2026",
                    "First Sunday of 2026",
                    "first-sunday-of-2026-2026-01-04-first-su",
                    "We began 2026 together in worship, thanksgiving and fellowship at Jesus Covenant. These moments are from our first Sunday service of the year.",
                    "fs2026-photo-01",
                    new DateTime(2026, 1, 3, 23, 0, 0, DateTimeKind.Utc),
                    true
                });

            migrationBuilder.InsertData(
                table: "GalleryPhotos",
                columns: new[] { "Id", "AlbumId", "File", "Caption", "AltText", "Seed", "SortOrder" },
                values: new object[,]
                {
                    { "fs2026-photo-01", "first-sunday-2026", "first-sunday-2026-women-group.jpeg", "", "", true, 0 },
                    { "fs2026-photo-02", "first-sunday-2026", "first-sunday-2026-church-family.jpeg", "", "", true, 1 },
                    { "fs2026-photo-03", "first-sunday-2026", "first-sunday-2026-family-pose.jpeg", "", "", true, 2 },
                    { "fs2026-photo-04", "first-sunday-2026", "first-sunday-2026-men-group.jpeg", "", "", true, 3 },
                    { "fs2026-photo-05", "first-sunday-2026", "first-sunday-2026-outdoor-group.jpeg", "", "", true, 4 },
                    { "fs2026-photo-06", "first-sunday-2026", "first-sunday-2026-couple.jpeg", "", "", true, 5 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "PastoralMessages",
                keyColumn: "Id",
                keyValue: "20261010watershealed");

            migrationBuilder.DeleteData(
                table: "GalleryPhotos",
                keyColumn: "Id",
                keyValues: new object[] { "fs2026-photo-01", "fs2026-photo-02", "fs2026-photo-03", "fs2026-photo-04", "fs2026-photo-05", "fs2026-photo-06" });

            migrationBuilder.DeleteData(
                table: "GalleryAlbums",
                keyColumn: "Id",
                keyValue: "first-sunday-2026");

            migrationBuilder.DropIndex(
                name: "IX_GalleryAlbums_Slug",
                table: "GalleryAlbums");

            migrationBuilder.DropColumn(
                name: "ScriptureReferences",
                table: "MonthlyThemes");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "GalleryPhotos");

            migrationBuilder.DropColumn(
                name: "CoverPhotoId",
                table: "GalleryAlbums");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "GalleryAlbums");
        }
    }
}
