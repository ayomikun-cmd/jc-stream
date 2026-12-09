using CovenantMedia.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using WebPush;
var builder = WebApplication.CreateBuilder(args);
// Unpacks skia-native.zip before any SkiaSharp call; see Infrastructure/NativeSkiaLibrary.cs.
CovenantMedia.Infrastructure.NativeSkiaLibrary.Install(builder.Environment.ContentRootPath);
builder.Services.AddControllersWithViews(o => { o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()); o.Filters.Add(new CovenantMedia.Infrastructure.AdminSessionRecoveryFilter()); });
// Postgres on Neon. Vercel injects DATABASE_URL; a plain connection string still works locally.
builder.Services.AddDbContext<MediaDbContext>(o => o.UseNpgsql(CovenantMedia.Infrastructure.DatabaseConnection.Resolve(builder.Configuration)));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o => {
 o.LoginPath = "/Admin/Account/Login"; o.AccessDeniedPath = o.LoginPath;
 o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.SameSite = SameSiteMode.Lax;
 o.ExpireTimeSpan = TimeSpan.FromHours(4); o.SlidingExpiration = false;
});
builder.Services.AddAuthorization();
builder.Services.AddMemoryCache();
// Records the start-up migration result so /health can report it; see Infrastructure/SchemaStatus.cs.
builder.Services.AddSingleton<CovenantMedia.Infrastructure.SchemaStatus>();
// Brotli/Gzip for HTML, JSON and static assets. Compression over HTTPS is off by default.
builder.Services.AddResponseCompression(o => { o.EnableForHttps = true; o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[] { "text/html" }); });
// Uploaded files go to Vercel Blob when a store is connected (BLOB_STORE_ID, written with the platform OIDC
// token), and to App_Data/wwwroot otherwise; a container's disk disappears when it scales to zero.
// See Services/MediaStorage.cs.
CovenantMedia.Services.MediaStorageRegistration.AddMediaStorage(builder.Services, builder.Configuration);
builder.Services.AddSingleton<CovenantMedia.Services.GalleryStore>();
builder.Services.AddSingleton<CovenantMedia.Services.PastoralMessageStore>();
// Sermon audio uploaded from the service editor; see Services/RecordingAudioStore.cs.
builder.Services.AddSingleton<CovenantMedia.Services.RecordingAudioStore>();
// A full service recording is larger than the 30 MB multipart default, so raise both form and request limits.
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = CovenantMedia.Services.RecordingAudioStore.MaxBytes);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = CovenantMedia.Services.RecordingAudioStore.UploadLimitBytes);
// Optional SMTP to the church team: new requests, new testimonies and broken replay links; see TeamNotifier.
builder.Services.AddScoped<CovenantMedia.Services.TeamNotifier>();
// Decides the live state, including the schedule fallback when nobody pressed Go live.
builder.Services.AddScoped<CovenantMedia.Services.LiveServiceResolver>();
builder.Services.Configure<CovenantMedia.Services.LivePushOptions>(builder.Configuration.GetSection(CovenantMedia.Services.LivePushOptions.SectionName));
builder.Services.AddScoped<CovenantMedia.Services.LivePushNotificationService>();
builder.Services.AddHttpClient<CovenantMedia.Services.MessageAssistant>(client => client.Timeout = TimeSpan.FromMinutes(5));
// A short timeout: a mount that does not answer must not hold up the Listen page.
// The admin "Add replay" panel reads a public video's title and poster, and the link check tests that it still
// plays. Both talk to Facebook and YouTube from the server, so they share one browser-like user agent and a
// timeout short enough to keep the admin page responsive.
builder.Services.AddHttpClient<CovenantMedia.Services.ReplayMetadataFetcher>(client => { client.Timeout = TimeSpan.FromSeconds(25); client.DefaultRequestHeaders.UserAgent.ParseAdd(CovenantMedia.Services.ReplayMetadataFetcher.UserAgent); });
builder.Services.AddHttpClient<CovenantMedia.Services.RecordingLinkChecker>(client => { client.Timeout = TimeSpan.FromSeconds(15); client.DefaultRequestHeaders.UserAgent.ParseAdd(CovenantMedia.Services.ReplayMetadataFetcher.UserAgent); });
builder.Services.AddSingleton<CovenantMedia.Services.RecordingPosterStore>();
// Uploaded photos are re-encoded to WebP so a phone on mobile data downloads a card, not a camera original.
builder.Services.AddSingleton<CovenantMedia.Services.ImageOptimizer>();
// Collects new Facebook Page and Instagram photos for review; nothing reaches the gallery without approval.
builder.Services.Configure<CovenantMedia.Services.SocialImportOptions>(builder.Configuration.GetSection(CovenantMedia.Services.SocialImportOptions.SectionName));
builder.Services.AddHttpClient(CovenantMedia.Services.SocialImporter.ClientName, client => { client.Timeout = TimeSpan.FromMinutes(2); client.DefaultRequestHeaders.UserAgent.ParseAdd("CovenantMedia-SocialImport/1.0"); });
builder.Services.AddSingleton<CovenantMedia.Services.SocialImporter>();
// Scheduled work runs from Vercel cron requests, not in-process timers: the container scales to zero when the
// site is idle, which stops a hosted service mid-wait. See Infrastructure/CronEndpoints.cs and vercel.json.
builder.Services.AddSingleton<CovenantMedia.Services.ReplayLinkWatchdog>();
// Anonymous first-party page/player counts; see Services/TrafficLog.cs.
builder.Services.AddSingleton<CovenantMedia.Services.TrafficLog>();
builder.Services.AddHttpClient<CovenantMedia.Services.ChurchAudioProbe>(client => { client.Timeout = TimeSpan.FromSeconds(3); client.DefaultRequestHeaders.UserAgent.ParseAdd("CovenantMedia-LiveCheck/1.0"); });
builder.Services.AddRateLimiter(o => {
 o.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit=5, Window=TimeSpan.FromMinutes(1), QueueLimit=0 }));
 o.AddPolicy("public-forms", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit=5, Window=TimeSpan.FromMinutes(10), QueueLimit=0 }));
});
var app = builder.Build();
if (args.Contains("--generate-vapid-keys"))
{
 var keys = VapidHelper.GenerateVapidKeys();
 Console.WriteLine("Add these once to the hosting environment as WebPush__PublicKey and WebPush__PrivateKey.");
 Console.WriteLine("Keep the private key secret. Do not put it in the deploy zip or share it in chat.");
 Console.WriteLine($"WebPush__PublicKey={keys.PublicKey}");
 Console.WriteLine($"WebPush__PrivateKey={keys.PrivateKey}");
 Console.WriteLine("WebPush__Subject=mailto:rccgjesuscovenant@yahoo.com");
 return;
}
if (args.Contains("--export-content") || args.Contains("--import-content"))
{
 var command = args.Contains("--export-content") ? "--export-content" : "--import-content";
 var position = Array.IndexOf(args, command);
 if(position + 1 >= args.Length) throw new ArgumentException("A private backup file path is required.");
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 if(command == "--export-content") await ContentBackup.ExportAsync(db, args[position+1]);
 // The import gets the store and the web root so restored gallery photos point at files that really exist.
 else await ContentBackup.ImportAsync(db, args[position+1],
  scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.IMediaStorage>(), app.Environment);
 return;
}
// Pushes files that already exist on this machine (an old backup's media folders) into the configured store.
if (args.Contains("--upload-media"))
{
 var position = Array.IndexOf(args, "--upload-media");
 if (position + 2 >= args.Length) throw new ArgumentException("A folder and a target prefix (gallery/, recordings/ or messages/) are required.");
 var sourceFolder = args[position + 1];
 var prefix = args[position + 2].TrimEnd('/') + "/";
 if (!Directory.Exists(sourceFolder)) throw new DirectoryNotFoundException(sourceFolder);
 var media = app.Services.GetRequiredService<CovenantMedia.Services.IMediaStorage>();
 var uploaded = 0;
 foreach (var file in Directory.EnumerateFiles(sourceFolder, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
 {
  var fileName = Path.GetFileName(file);
  if (fileName.Length == 0) continue;
  await using var content = File.OpenRead(file);
  await media.PutStreamAsync(prefix + fileName, content, CovenantMedia.Services.MediaKeys.ContentType(fileName));
  uploaded++;
 }
 Console.WriteLine($"Uploaded {uploaded} file(s) from {sourceFolder} to {prefix} ({(media.IsRemote ? "Vercel Blob" : "this machine's disk")}).");
 return;
}
// Restores the categories the first import skipped (events, giving accounts, ministries, pastor profiles) from
// a backup that has already had its services and gallery restored.
if (args.Contains("--import-extras"))
{
 var position = Array.IndexOf(args, "--import-extras");
 if (position + 1 >= args.Length) throw new ArgumentException("A private backup file path is required.");
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var report = await ContentBackup.ImportExtrasAsync(db, args[position + 1]);
 Console.WriteLine($"Events: {report.Events}, giving accounts: {report.GivingAccounts}, ministries: {report.Ministries}, pastor profiles: {report.Pastors}.");
 foreach (var note in report.Notes) Console.WriteLine("  " + note);
 return;
}
// Moves gallery photos that still read their bytes from wwwroot/images into the store, so the gallery no
// longer depends on files baked into a deploy. A photo already in the store is left alone, so a second run
// reports nothing to move.
if (args.Contains("--store-gallery-photos"))
{
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var media = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.IMediaStorage>();
 var photos = await db.GalleryPhotos.Where(x => x.Seed).ToListAsync();
 var moved = 0;
 foreach (var photo in photos)
 {
  var name = Path.GetFileName(photo.File);
  // The site already served the WebP copy of some of these, so that smaller file is the one to keep.
  var webp = Path.Combine(app.Environment.WebRootPath, "images", Path.GetFileNameWithoutExtension(name) + ".webp");
  var source = File.Exists(webp) ? webp : Path.Combine(app.Environment.WebRootPath, "images", name);
  if (!File.Exists(source))
  {
   Console.WriteLine($"{name}: no picture in wwwroot/images, left as it is.");
   continue;
  }
  var stored = Path.GetFileName(source);
  await using (var picture = File.OpenRead(source))
   await media.PutStreamAsync(CovenantMedia.Services.MediaKeys.Gallery + stored, picture, CovenantMedia.Services.MediaKeys.ContentType(stored));
  photo.File = stored;
  photo.Seed = false;
  moved++;
  Console.WriteLine($"gallery/{stored}");
 }
 await db.SaveChangesAsync();
 Console.WriteLine($"Moved {moved} photo(s) from wwwroot/images to the store ({(media.IsRemote ? "Vercel Blob" : "this machine's disk")}).");
 return;
}
// Wires photos that are already in the store into gallery albums, for a batch uploaded outside the admin or
// carried over from an older host. Running it twice adds nothing: a file any album lists is skipped.
if (args.Contains("--adopt-gallery"))
{
 var position = Array.IndexOf(args, "--adopt-gallery");
 if (position + 1 >= args.Length) throw new ArgumentException("A gallery manifest file path is required.");
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var media = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.IMediaStorage>();
 await CovenantMedia.Services.GalleryImport.AdoptAsync(db, media, args[position + 1]);
 return;
}
// Moves photos the store already holds from one album to another, for pictures a draft album kept and the
// church now wants in the album it shows. No file is copied: both albums read the same store file. The file
// argument takes a comma-separated list, so one run moves a whole album.
if (args.Contains("--move-gallery-photo"))
{
 var position = Array.IndexOf(args, "--move-gallery-photo");
 if (position + 2 >= args.Length) throw new ArgumentException("Photo file names and a destination album title are required.");
 var names = args[position + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
  .Select(x => Path.GetFileName(x.Replace('\\', '/'))).ToList();
 if (names.Count == 0) throw new ArgumentException("Photo file names and a destination album title are required.");
 var title = args[position + 2].Trim();
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 // The gallery holds a few hundred rows at most, so matching the name in memory is simpler than a path query.
 var photos = await db.GalleryPhotos.Include(x => x.Album).ToListAsync();
 var target = await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Title == title)
  ?? throw new InvalidOperationException($"No album is titled {title}.");
 var moved = 0;
 foreach (var name in names)
 {
  var photo = photos.FirstOrDefault(x => string.Equals(Path.GetFileName(x.File), name, StringComparison.OrdinalIgnoreCase))
   ?? throw new InvalidOperationException($"No album lists a photo named {name}.");
  if (photo.AlbumId == target.Id)
  {
   Console.WriteLine($"{name} is already in {target.Title}.");
   continue;
  }
  var from = photo.Album;
  // A cover must point at a photo the album keeps, or the album card shows nothing.
  if (from is not null && from.CoverPhotoId == photo.Id)
   from.CoverPhotoId = photos.Where(x => x.AlbumId == from.Id && x.Id != photo.Id)
    .OrderBy(x => x.SortOrder).Select(x => x.Id).FirstOrDefault();
  photo.AlbumId = target.Id;
  photo.SortOrder = target.Photos.Count == 0 ? 0 : target.Photos.Max(x => x.SortOrder) + 1;
  if (string.IsNullOrWhiteSpace(target.CoverPhotoId)) target.CoverPhotoId = photo.Id;
  moved++;
 }
 await db.SaveChangesAsync();
 Console.WriteLine($"Moved {moved} photo(s) to {target.Title}, now {target.Photos.Count} photo(s).");
 return;
}
// Lists every file the gallery folder of the media store holds, so a photo that no page shows can be found.
if (args.Contains("--list-gallery-store"))
{
 using var scope = app.Services.CreateScope();
 var media = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.IMediaStorage>();
 var files = await media.ListAsync(CovenantMedia.Services.MediaKeys.Gallery);
 foreach (var file in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) Console.WriteLine(file);
 Console.WriteLine($"{files.Count} file(s) in {CovenantMedia.Services.MediaKeys.Gallery}");
 return;
}
// Finds the files in the gallery folder of the store that no album lists, which are usually a second copy of a
// photo that was uploaded twice. Without --apply it only prints them.
if (args.Contains("--sweep-gallery-store"))
{
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var media = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.IMediaStorage>();
 var referenced = (await db.GalleryPhotos.AsNoTracking().Select(x => x.File).ToListAsync())
  .Select(name => Path.GetFileName(name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
 var unused = (await media.ListAsync(CovenantMedia.Services.MediaKeys.Gallery))
  .Select(name => Path.GetFileName(name))
  .Where(name => name.Length > 0 && !referenced.Contains(name))
  .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
  .ToList();
 foreach (var name in unused) Console.WriteLine(name);
 Console.WriteLine($"{unused.Count} gallery file(s) that no album lists.");
 if (unused.Count > 0 && args.Contains("--apply"))
 {
  foreach (var name in unused) await media.DeleteAsync(CovenantMedia.Services.MediaKeys.Gallery + name);
  Console.WriteLine($"Deleted {unused.Count} file(s) from the store.");
 }
 return;
}
// Removes an album the church no longer wants, with its photos and their files in the store. The command asks
// for the album title, prints what it will remove, and does nothing when the title matches no album.
if (args.Contains("--delete-gallery-album"))
{
 var position = Array.IndexOf(args, "--delete-gallery-album");
 if (position + 1 >= args.Length) throw new ArgumentException("An album title is required.");
 var title = args[position + 1].Trim();
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var store = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.GalleryStore>();
 var album = await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Title == title)
  ?? throw new InvalidOperationException($"No album is titled {title}.");
 var photos = album.Photos.ToList();
 foreach (var photo in photos) await store.DeletePhotoAsync(photo);
 db.GalleryPhotos.RemoveRange(photos);
 db.GalleryAlbums.Remove(album);
 await db.SaveChangesAsync();
 Console.WriteLine($"Deleted \"{album.Title}\" ({album.Published switch { true => "published", false => "draft" }}) with {photos.Count} photo(s) and their files.");
 return;
}
// Writes the albums in the database out as a manifest, so an edit made in Admin can become the record that a
// restore or another machine uses.
if (args.Contains("--export-gallery-manifest"))
{
 var position = Array.IndexOf(args, "--export-gallery-manifest");
 if (position + 1 >= args.Length) throw new ArgumentException("A manifest file path is required.");
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 await CovenantMedia.Services.GalleryImport.ExportAsync(db, args[position + 1]);
 return;
}
// Adds a service and its replay link from the command line, for a Sunday the media team has not entered yet.
if (args.Contains("--add-service"))
{
 var position = Array.IndexOf(args, "--add-service");
 if (position + 3 >= args.Length) throw new ArgumentException("A title, a UTC date/time and a recording URL are required.");
 var when = DateTime.Parse(args[position + 2], System.Globalization.CultureInfo.InvariantCulture,
  System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal);
 var (link, platform) = CovenantMedia.Models.RecordingLinks.Identify(args[position + 3]);
 if (platform is not ("youtube" or "facebook")) throw new ArgumentException("Use a YouTube or Facebook video link.");
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var service = new CovenantMedia.Models.Service { Title = args[position + 1], StartsAtUtc = when, IsPublished = true, IsLive = false };
 if (platform == "youtube") service.YouTubeRecordingUrl = link; else service.FacebookRecordingUrl = link;
 db.Services.Add(service);
 await db.SaveChangesAsync();
 Console.WriteLine($"Added service {service.Id}: {service.Title} on {service.StartsAtUtc:u} with a {platform} replay.");
 return;
}
// Fills in a poster frame for a service that has a replay link but no picture, for a link attached before the
// site read posters or a fetch that failed that day. A service that already shows a poster is left alone.
if (args.Contains("--refresh-posters"))
{
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var fetcher = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.ReplayMetadataFetcher>();
 var posters = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.RecordingPosterStore>();
 var candidates = await db.Services
  .Where(x => (x.ThumbnailUrl == null || x.ThumbnailUrl == "") && (x.FacebookRecordingUrl != null || x.YouTubeRecordingUrl != null))
  .OrderByDescending(x => x.StartsAtUtc).Take(50).ToListAsync();
 var saved = 0;
 foreach (var service in candidates)
 {
  var link = !string.IsNullOrWhiteSpace(service.YouTubeRecordingUrl) ? service.YouTubeRecordingUrl! : service.FacebookRecordingUrl!;
  var metadata = await fetcher.FetchAsync(link, CancellationToken.None);
  var poster = metadata.Poster is { Length: > 0 }
   ? await posters.SaveAsync(metadata.Poster, metadata.PosterContentType, metadata.Title ?? service.Title)
   : null;
  if (poster is null)
  {
   Console.WriteLine($"{service.Title}: no poster ({metadata.PosterError ?? metadata.Error ?? "the video has no poster image"})");
   continue;
  }
  service.ThumbnailUrl = poster;
  await db.SaveChangesAsync();
  saved++;
  Console.WriteLine($"{service.Title}: poster saved.");
 }
 Console.WriteLine($"Poster saved for {saved} of {candidates.Count} service(s) that had none.");
 return;
}
// Sets the theme of the month without opening the admin, for the hosting environment where there is no shell.
if (args.Contains("--set-theme"))
{
 var position = Array.IndexOf(args, "--set-theme");
 if (position + 2 >= args.Length) throw new ArgumentException("A theme and its scripture reference are required.");
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var theme = await db.MonthlyThemes.OrderBy(x => x.Id).FirstOrDefaultAsync();
 if (theme is null) { theme = new CovenantMedia.Models.MonthlyTheme(); db.MonthlyThemes.Add(theme); }
 theme.Theme = args[position + 1];
 theme.ScriptureReferences = args[position + 2];
 theme.UpdatedUtc = DateTime.UtcNow;
 await db.SaveChangesAsync();
 Console.WriteLine("Theme of the month is now \"" + theme.Theme + "\" (" + theme.ScriptureReferences + ").");
 return;
}
if (args.Contains("--migrate"))
{
 using var scope = app.Services.CreateScope();
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 await db.Database.MigrateAsync();
 if (args.Contains("--seed-demo")) await DemoData.SeedAsync(db);
 if (args.Contains("--retire-demo"))
 {
  // Retire only the untouched placeholder entries created by this project's seed.
  var examples = await db.Services.Where(x => x.Description != null && x.Description.StartsWith("Sample service.") && (x.Title == "A faith that carries us" || x.Title == "Grace for the journey" || x.Title == "Rooted in His love")).ToListAsync();
  foreach (var example in examples) { example.IsPublished = false; example.IsLive = false; }
  await db.SaveChangesAsync();
 }
 return;
}
// Import local JSON catalogs from the hosting server after its database has been migrated.
// This keeps existing gallery photos and pastoral notes available during the move to SQL.
using (var scope = app.Services.CreateScope())
{
 var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
 var schemaStatus = app.Services.GetRequiredService<CovenantMedia.Infrastructure.SchemaStatus>();
 if (await db.Database.CanConnectAsync())
 {
  // Apply pending migrations on start-up: shared hosting gives us no shell, so a deploy that adds a
  // column has to bring the schema with it. A failure must not take the site down, so it is logged with
  // the migrations that were still pending and the one-time legacy import below is skipped.
  var schemaCurrent = false;
  var pending = new List<string>();
  try
  {
   pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
   if (pending.Count > 0) await db.Database.MigrateAsync();
   schemaCurrent = true;
   schemaStatus.Applied(pending.Count);
   if (pending.Count > 0) app.Logger.LogInformation("Applied {Count} database migration(s) on start-up: {Migrations}", pending.Count, string.Join(", ", pending));
   else app.Logger.LogInformation("Database schema is current; no pending migrations.");
  }
  catch (Exception ex)
  {
   // A schema error must never stop the application: the pages that do not touch the new columns keep
   // working, and both this Critical line and /health report exactly what did not apply.
   schemaStatus.Failed(pending.Count);
   app.Logger.LogCritical(ex, "Database migrations could not be applied; the site is serving on the existing schema. Pending: {Migrations}", string.Join(", ", pending));
  }
  if (schemaCurrent && !await db.GalleryAlbums.AnyAsync())
  {
   var legacyGallery = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.GalleryStore>();
   foreach (var album in await legacyGallery.All())
   {
    var localEventDate = album.Date.Date;
    album.Date = DateTime.SpecifyKind(album.Date.Date.AddHours(-1), DateTimeKind.Utc);
    foreach (var photo in album.Photos)
    {
     photo.AlbumId = album.Id;
     photo.AltText = string.IsNullOrWhiteSpace(photo.AltText) ? (string.IsNullOrWhiteSpace(photo.Caption) ? album.Title : photo.Caption) : photo.AltText;
    }
    album.Slug = string.IsNullOrWhiteSpace(album.Slug) ? CovenantMedia.Services.GallerySlug.Create(album.Title, localEventDate, album.Id) : album.Slug;
    album.CoverPhotoId ??= album.Photos.FirstOrDefault()?.Id;
    for (var i = 0; i < album.Photos.Count; i++) album.Photos[i].SortOrder = i;
    db.GalleryAlbums.Add(album);
   }
   await db.SaveChangesAsync();
  }
  if (schemaCurrent && !await db.PastoralMessages.AnyAsync())
  {
   var legacyMessages = scope.ServiceProvider.GetRequiredService<CovenantMedia.Services.PastoralMessageStore>();
   foreach (var message in await legacyMessages.All())
   {
    if (string.IsNullOrWhiteSpace(message.Id)) message.Id = Guid.NewGuid().ToString("N");
    db.PastoralMessages.Add(message);
   }
   await db.SaveChangesAsync();
  }
 }
 else
 {
  // Wrong connection string or an unreachable database: skip migrations entirely and say so, rather than
  // retrying on every request or stopping the process.
  schemaStatus.Unreachable();
  app.Logger.LogCritical("Database {Database} could not be reached at start-up, so migrations were skipped.", db.Database.GetDbConnection().Database);
 }
}
// The site answered at jc-stream.vercel.app before it was renamed. That address stays attached to the project so
// links, bookmarks and printed QR codes keep working: every request to it is sent to the same page on the current
// host, permanently, and the old name is never indexed as a second copy of the site.
var canonicalHost = builder.Configuration["CanonicalHost"] ?? "jesuscovenant.vercel.app";
string[] legacyHosts = ["jc-stream.vercel.app"];
app.Use(async (context, next) =>
{
 if (legacyHosts.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
 {
  context.Response.StatusCode = StatusCodes.Status308PermanentRedirect;
  context.Response.Headers.Location = $"https://{canonicalHost}{context.Request.PathBase}{context.Request.Path}{context.Request.QueryString}";
  return;
 }
 await next();
});
// An album keeps the address it was given when it was created, so a corrected slug needs its old address to
// keep working: links, bookmarks and search results point at the old one. Add a line per retired album slug.
var retiredGallerySlugs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
 ["our-church-seed"] = "our-church",
 ["our-church-family-2026-12-06-church-f"] = "our-church-family-2026-10-04"
};
app.Use(async (context, next) =>
{
 const string albumPrefix = "/Gallery/Album/";
 var path = context.Request.Path.Value;
 if (path is not null && path.StartsWith(albumPrefix, StringComparison.OrdinalIgnoreCase) &&
  retiredGallerySlugs.TryGetValue(path[albumPrefix.Length..].TrimEnd('/'), out var currentSlug))
 {
  context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
  context.Response.Headers.Location = albumPrefix + currentSlug;
  return;
 }
 await next();
});
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Home/Error"); app.UseHsts(); app.UseHttpsRedirection(); }
// Compression must come before static files so CSS, JS and the offline page are compressed too.
app.UseResponseCompression();
// Baseline security headers. No inline scripts or styles are allowed: the only inline script is the JSON-LD
// data block (a non-executed data block) and the static offline page skips the policy below. media-src and
// connect-src allow https: because the admin can point live audio/video at any HTTPS HLS or MP3/MP4 provider.
const string ContentSecurityPolicy = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: https:; font-src 'self'; media-src 'self' blob: https:; connect-src 'self' https:; frame-src https://*.facebook.com https://*.youtube.com https://*.youtube-nocookie.com; worker-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'";
app.Use(async (context, next) =>
{
 var headers = context.Response.Headers;
 headers["X-Frame-Options"] = "SAMEORIGIN";
 headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
 headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=(), payment=(), usb=()";
 // /offline.html is a static page with no user input and keeps its inline style and script.
 if (!string.Equals(context.Request.Path.Value, "/offline.html", StringComparison.OrdinalIgnoreCase)) headers["Content-Security-Policy"] = ContentSecurityPolicy;
 await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
// Vercel calls these on the schedule in vercel.json. They do the work the old in-process timers did.
CovenantMedia.Infrastructure.CronEndpoints.MapCronEndpoints(app);
// Anonymous readiness probe, polled by scripts/uptime-check.ps1 and by an uptime monitor. It deliberately exposes no
// exception text, connection string or migration names: only whether the app answers, whether the database
// is reachable and whether the schema is current. 200 = healthy, 503 = degraded (site up, schema not applied).
app.MapGet("/health", async (MediaDbContext db, CovenantMedia.Infrastructure.SchemaStatus schema) =>
{
 var canReach = false;
 try { canReach = await db.Database.CanConnectAsync(); } catch { canReach = false; }
 var storage = app.Services.GetRequiredService<CovenantMedia.Services.IMediaStorage>();
 var storageWritable = storage.CanWrite;
 var healthy = canReach && schema.IsCurrent == true && storageWritable;
 return Results.Json(new
 {
  app = "ok",
  database = canReach ? "ok" : "unreachable",
  schema = !canReach ? "unknown" : schema.IsCurrent == true ? "current" : "error",
  pendingMigrations = schema.PendingCount,
  note = schema.Reason,
  // "disk" means uploads land on the container's own filesystem and are lost when it scales to zero.
  storage = storage.IsRemote ? "vercel-blob" : "disk",
  // False means files can be read from the store but uploads have no credential.
  storageWritable,
  // "oidc" means the platform's own rotating token is authenticating uploads; "static-token" a pasted one;
  // "none" means uploads have no credential. Never the value itself.
  storageCredential = storage is CovenantMedia.Services.VercelBlobStorage credential ? credential.CredentialKind : "disk",
  // "unavailable" means photos are stored in their original format; see Infrastructure/NativeSkiaLibrary.cs.
  imageLibrary = CovenantMedia.Infrastructure.NativeSkiaLibrary.UnavailableReason is null ? "ok" : "unavailable",
  imageNote = CovenantMedia.Infrastructure.NativeSkiaLibrary.UnavailableReason
 }, statusCode: healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
});
// Serves uploaded sermon audio. A player seeks by asking for one byte range, so that range is asked of the store
// instead of the whole file being pulled through the app: Results.Stream cannot do this for a blob, because the
// network stream it receives has no length and cannot seek, so it answered 200 with all 79 MB and seeking waited.
app.MapGet("/recordings/{file}", async (string file, HttpContext http, CovenantMedia.Services.RecordingAudioStore recordings) =>
{
 var url = CovenantMedia.Services.RecordingAudioStore.UrlPrefix + file;
 var total = await recordings.LengthAsync(url, http.RequestAborted);
 if (total is null or <= 0) return Results.NotFound();
 var range = CovenantMedia.Infrastructure.ByteRange.Parse(http.Request.Headers.Range.ToString(), total.Value);
 http.Response.Headers.AcceptRanges = "bytes";
 if (range.Unsatisfiable)
 {
  http.Response.Headers.ContentRange = $"bytes */{total.Value}";
  return Results.StatusCode(StatusCodes.Status416RangeNotSatisfiable);
 }
 var slice = await recordings.OpenRangeAsync(url, range.Start, range.End - range.Start + 1, http.RequestAborted);
 if (slice is null) return Results.NotFound();
 http.Response.StatusCode = range.IsPartial ? StatusCodes.Status206PartialContent : StatusCodes.Status200OK;
 http.Response.ContentType = "audio/mpeg";
 http.Response.ContentLength = slice.Length;
 if (range.IsPartial) http.Response.Headers.ContentRange = $"bytes {slice.Start}-{slice.Start + slice.Length - 1}/{slice.TotalLength}";
 // Copy exactly the slice: a disk file stream runs to the end of the file, so copying it wholesale would write
 // more than the Content-Length above and Kestrel would abort the response.
 try
 {
  var buffer = new byte[81920];
  var remaining = slice.Length;
  await using (slice.Content)
  {
   while (remaining > 0)
   {
    var read = await slice.Content.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), http.RequestAborted);
    if (read == 0) break;
    await http.Response.Body.WriteAsync(buffer.AsMemory(0, read), http.RequestAborted);
    remaining -= read;
   }
  }
 }
 // A player that seeks away abandons the response it started; that is normal, not a failure to log.
 catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested) { }
 return Results.Empty;
});
// Replay posters live only in the media store. No poster is committed under wwwroot/images/messages, so a
// replaced poster in the store always shows and an old committed copy can never win as a static file.
app.MapGet("/images/messages/{file}", async (string file, CovenantMedia.Services.RecordingPosterStore posters) =>
{
 var stream = await posters.OpenAsync(file);
 return stream is null ? Results.NotFound() : Results.Stream(stream, CovenantMedia.Services.MediaKeys.ContentType(file));
});
// A page view or a player start. Small, anonymous and same-origin only: nothing personal is stored.
app.MapPost("/api/traffic", async (HttpContext context, CovenantMedia.Services.TrafficLog traffic) =>
{
 context.Response.Headers.CacheControl = "no-store";
 if (context.Request.ContentLength > 2048) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
 if (!context.Request.HasJsonContentType()) return Results.BadRequest();
 var payload = await context.Request.ReadFromJsonAsync<TrafficBeacon>();
 if (payload is null) return Results.BadRequest();
 traffic.Record(payload.Path, payload.Kind);
 return Results.NoContent();
});
app.MapControllerRoute("areas", "{area:exists}/{controller=Services}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
public partial class Program {}
public sealed record TrafficBeacon(string? Path, string? Kind);
