using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Data;
public class MediaDbContext(DbContextOptions<MediaDbContext> options) : DbContext(options)
{
 public DbSet<Service> Services => Set<Service>();
 public DbSet<Speaker> Speakers => Set<Speaker>();
 public DbSet<Series> Series => Set<Series>();
 public DbSet<GivingAccount> GivingAccounts => Set<GivingAccount>();
 public DbSet<VisitorRequest> VisitorRequests => Set<VisitorRequest>();
 public DbSet<EventAnnouncement> EventAnnouncements => Set<EventAnnouncement>();
 public DbSet<PastorProfile> PastorProfiles => Set<PastorProfile>();
 public DbSet<MinistryGroup> MinistryGroups => Set<MinistryGroup>();
 public DbSet<GalleryAlbum> GalleryAlbums => Set<GalleryAlbum>();
 public DbSet<GalleryPhoto> GalleryPhotos => Set<GalleryPhoto>();
 public DbSet<SocialImportPhoto> SocialImportPhotos => Set<SocialImportPhoto>();
 public DbSet<WeeklyBulletin> WeeklyBulletins => Set<WeeklyBulletin>();
 public DbSet<BulletinSubscriber> BulletinSubscribers => Set<BulletinSubscriber>();
 public DbSet<Testimony> Testimonies => Set<Testimony>();
 public DbSet<PastoralMessage> PastoralMessages => Set<PastoralMessage>();
 public DbSet<PushSubscriptionRecord> PushSubscriptions => Set<PushSubscriptionRecord>();
 public DbSet<MonthlyTheme> MonthlyThemes => Set<MonthlyTheme>();
 public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();
 protected override void OnModelCreating(ModelBuilder b)
 {
  b.Entity<Service>().HasOne(x => x.Speaker).WithMany(x => x.Services).HasForeignKey(x => x.SpeakerId).OnDelete(DeleteBehavior.SetNull);
  b.Entity<Service>().HasOne(x => x.Series).WithMany(x => x.Services).HasForeignKey(x => x.SeriesId).OnDelete(DeleteBehavior.SetNull);
  b.Entity<Service>().HasIndex(x => new { x.IsPublished, x.StartsAtUtc });
  // One live service at most. Postgres spells a partial index as a predicate on the quoted column.
  b.Entity<Service>().HasIndex(x => x.IsLive).IsUnique().HasFilter("\"IsLive\"");
  b.Entity<GivingAccount>().HasIndex(x => new { x.IsActive, x.DisplayOrder });
  b.Entity<GivingAccount>().HasData(new GivingAccount { Id = 1, AccountName = "R. C .C. G JESUS COVENANT", BankName = "Guaranty Trust Bank", AccountNumber = "0029414689", IsActive = true, DisplayOrder = 0 });
  b.Entity<VisitorRequest>().HasIndex(x => new { x.Status, x.CreatedUtc });
  b.Entity<EventAnnouncement>().HasIndex(x => new { x.IsPublished, x.StartsAtUtc });
  b.Entity<PastorProfile>().HasData(new PastorProfile { Id = 1, Name = "Dr. Morakinyo Oloyede", Role = "Pastor-in-Charge of Zone, RCCG Jesus Covenant", Biography = "An author, pastor, mentor and teacher of the Word, Dr. Oloyede is a visionary leader and a soldier of Christ, serving the church through the gospel of Jesus Christ.", PhotoUrl = "/images/pastor-morakinyo-oloyede.jpg" });
  b.Entity<MinistryGroup>().HasData(new MinistryGroup { Id = 1, Name = "Children’s Church", Description = "Children’s Church is available during services. Speak with a welcome team member when you arrive and they will point you in the right direction.", MeetingInfo = "During church services", DisplayOrder = 0, IsPublished = true });
  b.Entity<GalleryPhoto>().HasOne(x => x.Album).WithMany(x => x.Photos).HasForeignKey(x => x.AlbumId).OnDelete(DeleteBehavior.Cascade);
  b.Entity<GalleryAlbum>().HasIndex(x => x.Slug).IsUnique();
  // One row per post, so a photo already imported (or rejected) is never downloaded again.
  b.Entity<SocialImportPhoto>().HasIndex(x => new { x.Source, x.ExternalId }).IsUnique();
  b.Entity<SocialImportPhoto>().HasIndex(x => new { x.Status, x.DiscoveredUtc });
  b.Entity<WeeklyBulletin>().HasIndex(x => new { x.IsPublished, x.IssueDateUtc });
  b.Entity<BulletinSubscriber>().HasIndex(x => x.Email).IsUnique();
  b.Entity<Testimony>().HasIndex(x => new { x.IsApproved, x.CreatedUtc });
  b.Entity<PastoralMessage>().HasIndex(x => new { x.IsPublished, x.PostedAtUtc });
  // One settings row, always Id 1: no identity column, and seeded so the admin form always has a row to edit.
  b.Entity<SiteSetting>().Property(x => x.Id).ValueGeneratedNever();
  b.Entity<SiteSetting>().HasData(new SiteSetting { Id = 1 });
     b.Entity<MonthlyTheme>().HasData(new MonthlyTheme { Id = 1, Theme = "Before The Heaven Open", ScriptureReferences = "1 Kings 18:41-46", UpdatedUtc = new DateTime(2026, 11, 19, 0, 0, 0, DateTimeKind.Utc) });
  // Index a fixed-size SHA-256 hash: push URLs can exceed SQL Server's index-key limit.
  b.Entity<PushSubscriptionRecord>().HasIndex(x => x.EndpointHash).IsUnique();
 }
}
