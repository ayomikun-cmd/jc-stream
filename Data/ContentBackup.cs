using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using CovenantMedia.Models;
using CovenantMedia.Services;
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
  List<SiteSetting>? Settings = null)
 {
  /// <summary>Row-by-row remarks from a restore, such as a skipped duplicate; never written to the file.</summary>
  [JsonIgnore] public List<string> ExtraNotes { get; } = [];
 }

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

 public static async Task ImportAsync(MediaDbContext db, string path, IMediaStorage? storage = null,
  IWebHostEnvironment? environment = null)
 {
  await using var file = File.OpenRead(path);
  var data = await JsonSerializer.DeserializeAsync<Snapshot>(file) ?? throw new InvalidDataException("Empty backup.");
  if(data.Version is not (1 or 2)) throw new InvalidDataException("Unsupported backup version.");
  // SQL Server stored these dates as UTC but JSON turns them back into Unspecified, which Npgsql refuses for
  // timestamptz. Every date the site records is UTC, so say so before anything is validated or saved.
  NormalizeUtcDates(data);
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
   // An older backup names the pictures it kept in wwwroot/images and marks them as shipped. Point every photo
   // at a file that is really in the store, so a restore never leaves pictures that cannot be opened.
   if (storage is not null) await MatchGalleryFilesAsync(albums, storage, environment);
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
  // Events, giving accounts, ministries and pastor profiles restore the same way whether this is a full
  // restore or the one-off --import-extras run, so a backup never silently loses a category.
  await RestoreExtrasAsync(db, data, data.ExtraNotes);
  await transaction.CommitAsync();
 }

 /// <summary>What --import-extras did, so the caller can say exactly which categories came across.</summary>
 public sealed record ExtraImport(int Events, int GivingAccounts, int Ministries, int Pastors, IReadOnlyList<string> Notes);

 /// <summary>
 /// Restores the categories the original import skipped. It merges instead of skipping a whole table: the
 /// Postgres schema seeds one giving account, one ministry and one pastor, and the live site's rows are those
 /// same entries, so a match on the natural key updates the seed rather than duplicating it.
 /// </summary>
 public static async Task<ExtraImport> ImportExtrasAsync(MediaDbContext db, string path)
 {
  await using var file = File.OpenRead(path);
  var data = await JsonSerializer.DeserializeAsync<Snapshot>(file) ?? throw new InvalidDataException("Empty backup.");
  if(data.Version is not (1 or 2)) throw new InvalidDataException("Unsupported backup version.");
  NormalizeUtcDates(data);
  data.ExtraNotes.Clear();
  await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
  var counts = await RestoreExtrasAsync(db, data, data.ExtraNotes);
  await transaction.CommitAsync();
  return new ExtraImport(counts.Events, counts.GivingAccounts, counts.Ministries, counts.Pastors, data.ExtraNotes.ToList());
 }

 private static async Task<(int Events, int GivingAccounts, int Ministries, int Pastors)> RestoreExtrasAsync(
  MediaDbContext db, Snapshot data, List<string> notes)
 {
  var events = 0;
  foreach (var item in data.Events ?? [])
  {
   if (!Valid(item, "event", notes)) continue;
   item.Id = 0;
   if (await db.EventAnnouncements.AnyAsync(x => x.Title == item.Title && x.StartsAtUtc == item.StartsAtUtc))
   {
    notes.Add($"Event already present: {item.Title}.");
    continue;
   }
   db.EventAnnouncements.Add(item);
   events++;
  }

  var giving = 0;
  foreach (var item in data.GivingAccounts ?? [])
  {
   if (!Valid(item, "giving account", notes)) continue;
   // The account number is what the church actually recognises the account by.
   var existing = await db.GivingAccounts.FirstOrDefaultAsync(x => x.AccountNumber == item.AccountNumber);
   if (existing is null)
   {
    item.Id = 0;
    db.GivingAccounts.Add(item);
   }
   else
   {
    existing.AccountName = item.AccountName;
    existing.BankName = item.BankName;
    existing.PaymentUrl = item.PaymentUrl;
    existing.IsActive = item.IsActive;
    existing.DisplayOrder = item.DisplayOrder;
   }
   giving++;
  }

  var ministries = 0;
  foreach (var item in data.Ministries ?? [])
  {
   if (!Valid(item, "ministry", notes)) continue;
   var existing = await db.MinistryGroups.FirstOrDefaultAsync(x => x.Name == item.Name);
   if (existing is null)
   {
    item.Id = 0;
    db.MinistryGroups.Add(item);
   }
   else
   {
    existing.Description = item.Description;
    existing.MeetingInfo = item.MeetingInfo;
    existing.MoreInfoUrl = item.MoreInfoUrl;
    existing.DisplayOrder = item.DisplayOrder;
    existing.IsPublished = item.IsPublished;
   }
   ministries++;
  }

  var pastors = 0;
  foreach (var item in data.Pastors ?? [])
  {
   if (!Valid(item, "pastor profile", notes)) continue;
   var existing = await db.PastorProfiles.FirstOrDefaultAsync(x => x.Name == item.Name);
   if (existing is null)
   {
    item.Id = 0;
    db.PastorProfiles.Add(item);
   }
   else
   {
    existing.Role = item.Role;
    existing.Biography = item.Biography;
    existing.PhotoUrl = item.PhotoUrl;
   }
   pastors++;
  }

  await db.SaveChangesAsync();
  return (events, giving, ministries, pastors);
 }

 /// <summary>
 /// Points every restored gallery photo at a file in the store. A backup made before the gallery moved to the
 /// store names pictures such as worship.jpg and marks them as shipped; the store now holds the same picture,
 /// often as WebP under the same base name. The picture is matched by name first, then by base name, and a file
 /// that only exists in wwwroot/images on this machine is copied into the store. A photo with no file anywhere
 /// is reported, and its shipped flag is cleared so nothing tries to read a file from the deploy.
 /// </summary>
 private static async Task MatchGalleryFilesAsync(List<GalleryAlbum> albums, IMediaStorage storage,
  IWebHostEnvironment? environment)
 {
  var stored = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
  var byBaseName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
  foreach (var file in await storage.ListAsync(MediaKeys.Gallery))
  {
   var name = Path.GetFileName(file);
   if (name.Length == 0) continue;
   stored.TryAdd(name, name);
   byBaseName.TryAdd(Path.GetFileNameWithoutExtension(name), name);
  }

  var matched = 0;
  var renamed = 0;
  var copied = 0;
  var unmatched = 0;
  foreach (var photo in albums.SelectMany(album => album.Photos ?? []))
  {
   var name = Path.GetFileName((photo.File ?? "").Replace('\\', '/'));
   var match = stored.GetValueOrDefault(name);
   if (match is null && byBaseName.TryGetValue(Path.GetFileNameWithoutExtension(name), out var sameName)) match = sameName;
   if (match is null && environment is not null)
   {
    match = await CopyFromWebRootAsync(name, storage, environment);
    if (match is not null) copied++;
   }
   if (match is null)
   {
    unmatched++;
    Console.WriteLine($"Gallery photo {name} has no file in the store or in wwwroot/images; its album will show a gap.");
   }
   else
   {
    if (!string.Equals(photo.File, match, StringComparison.Ordinal)) renamed++;
    matched++;
    photo.File = match;
   }
   // Nothing reads from wwwroot any more, so the flag must never send a reader there.
   photo.Seed = false;
  }
  Console.WriteLine($"Gallery restore: {matched} of {albums.Sum(a => a.Photos?.Count ?? 0)} photo(s) matched to the {stored.Count} file(s) in the store ({renamed} renamed, {copied} copied from wwwroot/images), {unmatched} with no file.");
 }

 /// <summary>Copies one of the site's own pictures from wwwroot/images into the store and returns its stored name.</summary>
 private static async Task<string?> CopyFromWebRootAsync(string name, IMediaStorage storage, IWebHostEnvironment environment)
 {
  if (name.Length == 0) return null;
  var images = Path.Combine(environment.WebRootPath, "images");
  var source = new[]
  {
   Path.Combine(images, name),
   Path.Combine(images, Path.GetFileNameWithoutExtension(name) + ".webp")
  }.FirstOrDefault(File.Exists);
  if (source is null) return null;
  var storedName = Path.GetFileName(source);
  await using var picture = File.OpenRead(source);
  await storage.PutStreamAsync(MediaKeys.Gallery + storedName, picture, MediaKeys.ContentType(storedName));
  return storedName;
 }

 /// <summary>One unusable row is reported and skipped; it must not cost the other categories their restore.</summary>
 private static bool Valid(object entity, string what, List<string> notes)
 {
  var results = new List<ValidationResult>();
  if (Validator.TryValidateObject(entity, new ValidationContext(entity), results, true)) return true;
  notes.Add($"Skipped an invalid {what}: {string.Join(" ", results.Select(r => r.ErrorMessage))}");
  return false;
 }

 /// <summary>
 /// Marks every unspecified DateTime in the backup as UTC. Without this a restore into Postgres fails on the
 /// first timestamp column, because Npgsql rejects a date that does not state its zone.
 /// </summary>
 private static void NormalizeUtcDates(object? node, HashSet<object>? seen = null)
 {
  if(node is null || node is string || node is DateTime) return;
  seen ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
  if(node is System.Collections.IEnumerable items)
  {
   foreach(var item in items) NormalizeUtcDates(item, seen);
   return;
  }
  if(!seen.Add(node)) return;
  foreach(var property in node.GetType().GetProperties())
  {
   if(!property.CanRead || property.GetIndexParameters().Length > 0) continue;
   if(property.PropertyType == typeof(DateTime) || property.PropertyType == typeof(DateTime?))
   {
    if(property.CanWrite && property.GetValue(node) is DateTime value && value.Kind == DateTimeKind.Unspecified)
     property.SetValue(node, property.PropertyType == typeof(DateTime)
      ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
      : (DateTime?)DateTime.SpecifyKind(value, DateTimeKind.Utc));
    continue;
   }
   // Collections (List<Service>, List<GalleryPhoto>) and nested objects are walked; the seen set stops loops.
   if(property.PropertyType.IsValueType) continue;
   NormalizeUtcDates(property.GetValue(node), seen);
  }
 }
}
