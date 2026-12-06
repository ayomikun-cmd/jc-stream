using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BulletinSubscribers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulletinSubscribers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EventAnnouncements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Summary = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    Details = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Location = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    MoreInfoUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    ImagePath = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    ImageAltText = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventAnnouncements", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GalleryAlbums",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Slug = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CoverPhotoId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Published = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GalleryAlbums", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GivingAccounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    BankName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AccountNumber = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    PaymentUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GivingAccounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MinistryGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    Description = table.Column<string>(type: "character varying(1200)", maxLength: 1200, nullable: false),
                    MeetingInfo = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    MoreInfoUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MinistryGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MonthlyThemes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Theme = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ScriptureReferences = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyThemes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PastoralMessages",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ScriptureReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ScriptureText = table.Column<string>(type: "character varying(2500)", maxLength: 2500, nullable: false),
                    Message = table.Column<string>(type: "character varying(6000)", maxLength: 6000, nullable: false),
                    PostedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PastoralMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PastorProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Role = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    Biography = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    PhotoUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PastorProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PushSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Endpoint = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    EndpointHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    P256dh = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Auth = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PushSubscriptions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Series",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Series", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SiteSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    ChurchLiveAudioUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SocialImportPhotos",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Permalink = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Caption = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    File = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PostedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DiscoveredUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ReviewedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AlbumId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    PhotoId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocialImportPhotos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Speakers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Biography = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Speakers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Testimonies",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    PublicDisplayName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Story = table.Column<string>(type: "character varying(2500)", maxLength: 2500, nullable: false),
                    ConsentToPublish = table.Column<bool>(type: "boolean", nullable: false),
                    IsApproved = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Testimonies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VisitorRequests",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsFirstTime = table.Column<bool>(type: "boolean", nullable: false),
                    GaveLifeToChrist = table.Column<bool>(type: "boolean", nullable: false),
                    WantsToJoin = table.Column<bool>(type: "boolean", nullable: false),
                    HasPrayerRequest = table.Column<bool>(type: "boolean", nullable: false),
                    WantsCounselling = table.Column<bool>(type: "boolean", nullable: false),
                    NeedsWelfareSupport = table.Column<bool>(type: "boolean", nullable: false),
                    WantsMembershipInformation = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VisitorRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WeeklyBulletins",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    FileName = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    IssueDateUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeeklyBulletins", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GalleryPhotos",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    AlbumId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    File = table.Column<string>(type: "text", nullable: false),
                    Caption = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AltText = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Seed = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GalleryPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GalleryPhotos_GalleryAlbums_AlbumId",
                        column: x => x.AlbumId,
                        principalTable: "GalleryAlbums",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Services",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Scripture = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SpeakerId = table.Column<int>(type: "integer", nullable: true),
                    SeriesId = table.Column<int>(type: "integer", nullable: true),
                    AudioOnly = table.Column<bool>(type: "boolean", nullable: false),
                    MessageDraft = table.Column<string>(type: "character varying(12000)", maxLength: 12000, nullable: true),
                    Transcript = table.Column<string>(type: "character varying(100000)", maxLength: 100000, nullable: true),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    IsLive = table.Column<bool>(type: "boolean", nullable: false),
                    FacebookLiveUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    YouTubeLiveUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    LiveAudioUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    VideoRecordingUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    FacebookRecordingUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    YouTubeRecordingUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    AudioRecordingUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    ThumbnailUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    RecordingCheckedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RecordingCheckStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    RecordingCheckNote = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Services", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Services_Series_SeriesId",
                        column: x => x.SeriesId,
                        principalTable: "Series",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Services_Speakers_SpeakerId",
                        column: x => x.SpeakerId,
                        principalTable: "Speakers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "GivingAccounts",
                columns: new[] { "Id", "AccountName", "AccountNumber", "BankName", "DisplayOrder", "IsActive", "PaymentUrl" },
                values: new object[] { 1, "R. C .C. G JESUS COVENANT", "0029414689", "Guaranty Trust Bank", 0, true, null });

            migrationBuilder.InsertData(
                table: "MinistryGroups",
                columns: new[] { "Id", "Description", "DisplayOrder", "IsPublished", "MeetingInfo", "MoreInfoUrl", "Name" },
                values: new object[] { 1, "Children’s Church is available during services. Speak with a welcome team member when you arrive and they will point you in the right direction.", 0, true, "During church services", null, "Children’s Church" });

            migrationBuilder.InsertData(
                table: "MonthlyThemes",
                columns: new[] { "Id", "ScriptureReferences", "Theme", "UpdatedUtc" },
                values: new object[] { 1, "1 Kings 18:41-46", "Before The Heaven Open", new DateTime(2026, 11, 19, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.InsertData(
                table: "PastorProfiles",
                columns: new[] { "Id", "Biography", "Name", "PhotoUrl", "Role" },
                values: new object[] { 1, "An author, pastor, mentor and teacher of the Word, Dr. Oloyede is a visionary leader and a soldier of Christ, serving the church through the gospel of Jesus Christ.", "Dr. Morakinyo Oloyede", "/images/pastor-morakinyo-oloyede.jpg", "Pastor-in-Charge of Zone, RCCG Jesus Covenant" });

            migrationBuilder.InsertData(
                table: "SiteSettings",
                columns: new[] { "Id", "ChurchLiveAudioUrl" },
                values: new object[] { 1, null });

            migrationBuilder.CreateIndex(
                name: "IX_BulletinSubscribers_Email",
                table: "BulletinSubscribers",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EventAnnouncements_IsPublished_StartsAtUtc",
                table: "EventAnnouncements",
                columns: new[] { "IsPublished", "StartsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GalleryAlbums_Slug",
                table: "GalleryAlbums",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GalleryPhotos_AlbumId",
                table: "GalleryPhotos",
                column: "AlbumId");

            migrationBuilder.CreateIndex(
                name: "IX_GivingAccounts_IsActive_DisplayOrder",
                table: "GivingAccounts",
                columns: new[] { "IsActive", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_PastoralMessages_IsPublished_PostedAtUtc",
                table: "PastoralMessages",
                columns: new[] { "IsPublished", "PostedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_EndpointHash",
                table: "PushSubscriptions",
                column: "EndpointHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Services_IsLive",
                table: "Services",
                column: "IsLive",
                unique: true,
                filter: "\"IsLive\"");

            migrationBuilder.CreateIndex(
                name: "IX_Services_IsPublished_StartsAtUtc",
                table: "Services",
                columns: new[] { "IsPublished", "StartsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Services_SeriesId",
                table: "Services",
                column: "SeriesId");

            migrationBuilder.CreateIndex(
                name: "IX_Services_SpeakerId",
                table: "Services",
                column: "SpeakerId");

            migrationBuilder.CreateIndex(
                name: "IX_SocialImportPhotos_Source_ExternalId",
                table: "SocialImportPhotos",
                columns: new[] { "Source", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SocialImportPhotos_Status_DiscoveredUtc",
                table: "SocialImportPhotos",
                columns: new[] { "Status", "DiscoveredUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Testimonies_IsApproved_CreatedUtc",
                table: "Testimonies",
                columns: new[] { "IsApproved", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_VisitorRequests_Status_CreatedUtc",
                table: "VisitorRequests",
                columns: new[] { "Status", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyBulletins_IsPublished_IssueDateUtc",
                table: "WeeklyBulletins",
                columns: new[] { "IsPublished", "IssueDateUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BulletinSubscribers");

            migrationBuilder.DropTable(
                name: "EventAnnouncements");

            migrationBuilder.DropTable(
                name: "GalleryPhotos");

            migrationBuilder.DropTable(
                name: "GivingAccounts");

            migrationBuilder.DropTable(
                name: "MinistryGroups");

            migrationBuilder.DropTable(
                name: "MonthlyThemes");

            migrationBuilder.DropTable(
                name: "PastoralMessages");

            migrationBuilder.DropTable(
                name: "PastorProfiles");

            migrationBuilder.DropTable(
                name: "PushSubscriptions");

            migrationBuilder.DropTable(
                name: "Services");

            migrationBuilder.DropTable(
                name: "SiteSettings");

            migrationBuilder.DropTable(
                name: "SocialImportPhotos");

            migrationBuilder.DropTable(
                name: "Testimonies");

            migrationBuilder.DropTable(
                name: "VisitorRequests");

            migrationBuilder.DropTable(
                name: "WeeklyBulletins");

            migrationBuilder.DropTable(
                name: "GalleryAlbums");

            migrationBuilder.DropTable(
                name: "Series");

            migrationBuilder.DropTable(
                name: "Speakers");
        }
    }
}
