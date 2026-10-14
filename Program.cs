using CovenantMedia.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using WebPush;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(o => { o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()); o.Filters.Add(new CovenantMedia.Infrastructure.AdminSessionRecoveryFilter()); });
builder.Services.AddDbContext<MediaDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("MediaDatabase"), sql => sql.UseCompatibilityLevel(120)));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o => {
 o.LoginPath = "/Admin/Account/Login"; o.AccessDeniedPath = o.LoginPath;
 o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.SameSite = SameSiteMode.Lax;
 o.ExpireTimeSpan = TimeSpan.FromHours(4); o.SlidingExpiration = false;
});
builder.Services.AddAuthorization();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<CovenantMedia.Services.GalleryStore>();
builder.Services.AddSingleton<CovenantMedia.Services.PastoralMessageStore>();
builder.Services.AddScoped<CovenantMedia.Services.VisitorNotificationService>();
builder.Services.Configure<CovenantMedia.Services.LivePushOptions>(builder.Configuration.GetSection(CovenantMedia.Services.LivePushOptions.SectionName));
builder.Services.AddScoped<CovenantMedia.Services.LivePushNotificationService>();
builder.Services.AddHttpClient<CovenantMedia.Services.MessageAssistant>(client => client.Timeout = TimeSpan.FromMinutes(5));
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
 else await ContentBackup.ImportAsync(db, args[position+1]);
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
 if (await db.Database.CanConnectAsync())
 {
  if (!await db.GalleryAlbums.AnyAsync())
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
  if (!await db.PastoralMessages.AnyAsync())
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
}
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Home/Error"); app.UseHsts(); app.UseHttpsRedirection(); }
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("areas", "{area:exists}/{controller=Services}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
public partial class Program {}
