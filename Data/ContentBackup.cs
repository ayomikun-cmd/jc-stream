using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Data;

/// <summary>
/// A portable copy of everything the church has typed into the site. Media files are not part of this JSON:
/// the admin backup download puts content.json and the uploaded audio and photos in one zip.
/// </summary>
public static class ContentBackup
{
 public sealed record Snapshot(
  int Version,
  DateTime CreatedUtc,
  List<Speaker> Speakers,
  List<Series> Series,
  List<Service> Services,
  List<GalleryAlbum>? GalleryAlbums = null,
  List<PastoralMessage>? PastoralMessages = null,
  List<Testimony>? Testimonies = null,
  List<VisitorRequest>? VisitorRequests = null,
  List<EventAnnouncement>? Events = null,
  List<GivingAccount>? GivingAccounts = null,
  List<MinistryGroup>? Ministries = null,
  List<PastorProfile>? Pastors = null,
  List<WeeklyBulletin>? Bulletins = null,
  List<BulletinSubscriber>? Subscribers = null,
  List<MonthlyTheme>? MonthlyThemes = null,
  List<SiteSetting>? Settings = null);

 public static async Task<Snapshot> ReadAsync(MediaDbContext db)
 {
  var albums = await db.GalleryAlbums.AsNoTracking().Include(x => x.Photos).ToListAsync();
  // A photo points back at its album; break the loop so the JSON writer does not chase it forever.
  foreach (var album in albums)
   foreach (var photo in album.Photos)
    photo.Album = null;
  return new Snapshot(2, DateTime.UtcNow,
   await db.Speakers.AsNoTracking().ToListAsync(),
   await db.Series.AsNoTracking().ToListAsync(),
   await db.Services.AsNoTracking().ToListAsync(),
   albums,
   await db.PastoralMessages.AsNoTracking().ToListAsync(),
   await db.Testimonies.AsNoTracking().ToListAsync(),
   await db.VisitorRequests.AsNoTracking().ToListAsync(),
   await db.EventAnnouncements.AsNoTracking().ToListAsync(),
   await db.GivingAccounts.AsNoTracking().ToListAsync(),
   await db.MinistryGroups.AsNoTracking().ToListAsync(),
   await db.PastorProfiles.AsNoTracking().ToListAsync(),
   await db.WeeklyBulletins.AsNoTracking().ToListAsync(),
   await db.BulletinSubscribers.AsNoTracking().ToListAsync(),
   await db.MonthlyThemes.AsNoTracking().ToListAsync(),
   await db.SiteSettings.AsNoTracking().ToListAsync());
 }

 public static async Task ExportAsync(MediaDbContext db, string path)
 {
  var data = await ReadAsync(db);
  // Never overwrite an existing backup. This file includes private drafts, transcripts and requests.
  await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
  await JsonSerializer.SerializeAsync(file, data);
 }

 public static async Task ImportAsync(MediaDbContext db, string path)
 {
  await using var file = File.OpenRead(path);
  var data = await JsonSerializer.DeserializeAsync<Snapshot>(file) ?? throw new InvalidDataException("Empty backup.");
  if(data.Version is not (1 or 2)) throw new InvalidDataException("Unsupported backup version.");
  foreach(var entity in data.Speakers.Cast<object>().Concat(data.Series).Concat(data.Services))
   Validator.ValidateObject(entity, new ValidationContext(entity), true);
  if(data.Speakers.Select(x=>x.Id).Distinct().Count()!=data.Speakers.Count ||
     data.Series.Select(x=>x.Id).Distinct().Count()!=data.Series.Count ||
     data.Services.Select(x=>x.Id).Distinct().Count()!=data.Services.Count || data.Services.Count(x=>x.IsLive)>1)
   throw new InvalidDataException("Invalid identities or live service state.");
  if(data.Services.Any(x=>x.SpeakerId.HasValue&&!data.Speakers.Any(s=>s.Id==x.SpeakerId) ||
                           x.SeriesId.HasValue&&!data.Series.Any(s=>s.Id==x.SeriesId)))
   throw new InvalidDataException("Missing speaker or series.");
  await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
  // A second run refuses to duplicate or replace hosted content.
  if(await db.Services.AnyAsync() || await db.Speakers.AnyAsync() || await db.Series.AnyAsync())
   throw new InvalidOperationException("Destination already contains content. Nothing imported.");
  var speakers = new Dictionary<int, Speaker>(); var series = new Dictionary<int, Series>();
  foreach(var item in data.Speakers) { var oldId=item.Id; item.Id=0; item.Services=[]; speakers.Add(oldId,item); db.Speakers.Add(item); }
  foreach(var item in data.Series) { var oldId=item.Id; item.Id=0; item.Services=[]; series.Add(oldId,item); db.Series.Add(item); }
  await db.SaveChangesAsync();
  foreach(var item in data.Services)
  {
   item.Id=0; item.RowVersion=[]; item.Speaker=null; item.Series=null;
   item.SpeakerId=item.SpeakerId.HasValue?speakers[item.SpeakerId.Value].Id:null;
   item.SeriesId=item.SeriesId.HasValue?series[item.SeriesId.Value].Id:null;
   db.Services.Add(item);
  }
  await db.SaveChangesAsync();

  // Gallery albums and pastoral notes keep their own string ids, so they restore as they were.
  if (data.GalleryAlbums is { Count: > 0 } albums && !await db.GalleryAlbums.AnyAsync())
  {
   foreach (var album in albums)
   {
    album.Photos ??= [];
    foreach (var photo in album.Photos) { photo.Album = null; photo.AlbumId = album.Id; }
    db.GalleryAlbums.Add(album);
   }
   await db.SaveChangesAsync();
  }
  if (data.PastoralMessages is { Count: > 0 } messages && !await db.PastoralMessages.AnyAsync())
  {
   foreach (var message in messages) db.PastoralMessages.Add(message);
   await db.SaveChangesAsync();
  }
  await transaction.CommitAsync();
 }
}
