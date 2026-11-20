using CovenantMedia.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using CovenantMedia.Models;
using CovenantMedia.Services;
using System.Security.Cryptography;
using System.Text;
namespace CovenantMedia.Controllers;
public class LiveController(MediaDbContext db, IConfiguration configuration, LivePushNotificationService pushNotifications, ChurchAudioProbe audioProbe) : Controller
{
 private void SetNextService() { var next=CovenantMedia.Services.UpcomingServiceScheduler.Next(DateTime.UtcNow); ViewBag.NextServiceUtc=new DateTimeOffset(next.StartsAtUtc,TimeSpan.Zero); ViewBag.NextServiceName=next.Name; }
 [HttpGet]
 [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
 public async Task<IActionResult> Status()
 {
  var nowUtc = DateTime.UtcNow;
  var service = await db.Services.AsNoTracking().Where(x => x.IsPublished && x.IsLive && x.StartsAtUtc <= nowUtc && x.StartsAtUtc >= nowUtc.AddHours(-5))
   .OrderByDescending(x => x.StartsAtUtc).Select(x => new { x.Id, x.Title, x.StartsAtUtc })
   .FirstOrDefaultAsync();
  return Json(new { isLive = service != null, title = service?.Title, liveToken = service == null ? null : $"{service.Id}:{service.StartsAtUtc.Ticks}", watchUrl = Url.Action(nameof(Watch), "Live"), listenUrl = Url.Action(nameof(Listen), "Live") });
 }
 [HttpGet]
 [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
 public IActionResult PushConfig() => pushNotifications.IsConfigured
  ? Json(new { publicKey = configuration["WebPush:PublicKey"] })
  : StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Live notifications are being set up." });

 [HttpPost, EnableRateLimiting("public-forms")]
 public async Task<IActionResult> SubscribePush([FromBody] BrowserPushSubscription input, CancellationToken cancellationToken)
 {
  if (!pushNotifications.IsConfigured) return StatusCode(StatusCodes.Status503ServiceUnavailable);
  if (input is null || !Uri.TryCreate(input.Endpoint, UriKind.Absolute, out var endpoint) || !IsTrustedPushEndpoint(endpoint) ||
      !string.IsNullOrEmpty(endpoint.UserInfo) || endpoint.AbsoluteUri.Length > 2048 ||
      string.IsNullOrWhiteSpace(input.Keys?.P256dh) || input.Keys.P256dh.Length > 256 || !IsBase64UrlKey(input.Keys.P256dh) ||
      string.IsNullOrWhiteSpace(input.Keys.Auth) || input.Keys.Auth.Length > 256 || !IsBase64UrlKey(input.Keys.Auth))
   return BadRequest(new { message = "This browser subscription could not be saved." });

  var endpointHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.AbsoluteUri)));
  var existing = await db.PushSubscriptions.SingleOrDefaultAsync(x => x.EndpointHash == endpointHash, cancellationToken);
  if (existing is null)
   db.PushSubscriptions.Add(new PushSubscriptionRecord { Endpoint = endpoint.AbsoluteUri, EndpointHash = endpointHash, P256dh = input.Keys.P256dh, Auth = input.Keys.Auth });
  else
  {
   existing.P256dh = input.Keys.P256dh;
   existing.Auth = input.Keys.Auth;
   existing.UpdatedAtUtc = DateTime.UtcNow;
  }
  await db.SaveChangesAsync(cancellationToken);
  return Ok(new { subscribed = true });
 }

 [HttpPost, EnableRateLimiting("public-forms")]
 public async Task<IActionResult> UnsubscribePush([FromBody] BrowserPushUnsubscribe input, CancellationToken cancellationToken)
 {
  if (string.IsNullOrWhiteSpace(input?.Endpoint) || !Uri.TryCreate(input.Endpoint, UriKind.Absolute, out var endpoint) || !IsTrustedPushEndpoint(endpoint))
   return BadRequest();
  var endpointHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.AbsoluteUri)));
  var existing = await db.PushSubscriptions.SingleOrDefaultAsync(x => x.EndpointHash == endpointHash, cancellationToken);
  if (existing is not null) { db.PushSubscriptions.Remove(existing); await db.SaveChangesAsync(cancellationToken); }
  return Ok(new { subscribed = false });
 }
 public async Task<IActionResult> Watch() { SetNextService(); var nowUtc=DateTime.UtcNow; var service=await db.Services.AsNoTracking().Include(x=>x.Speaker).SingleOrDefaultAsync(x=>x.IsPublished && x.IsLive && x.StartsAtUtc<=nowUtc && x.StartsAtUtc>=nowUtc.AddHours(-5)); await SetOfflineFallback(); return service?.AudioOnly==true ? RedirectToAction(nameof(Listen)) : View("Live",service); }
 public async Task<IActionResult> Listen(string? source)
 {
  SetNextService(); ViewBag.VideoAudio = source == "video"; ViewBag.Audio = true; await SetOfflineFallback();
  var nowUtc = DateTime.UtcNow;
  var service = await db.Services.AsNoTracking().Include(x => x.Speaker)
   .SingleOrDefaultAsync(x => x.IsPublished && x.IsLive && x.StartsAtUtc <= nowUtc && x.StartsAtUtc >= nowUtc.AddHours(-5));
  var churchAudio = (await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1))?.ChurchLiveAudioUrl;
  ViewBag.ChurchAudioUrl = churchAudio;
  // The church-wide mount is only the fallback for a service without an audio URL of its own, so it is
  // offered just when it answers; a service's own URL is used exactly as the media team set it.
  if (string.IsNullOrWhiteSpace(service?.LiveAudioUrl) && churchAudio is not null &&
      !await audioProbe.IsAnsweringAsync(churchAudio, HttpContext.RequestAborted))
   ViewBag.ChurchAudioUrl = null;
  return View("Live", service);
 }
 // Recorded services, newest first. Only services with a recording are offered as a replay here;
 // everything published (recorded or not) still appears under Messages.
 private async Task SetOfflineFallback() { ViewBag.LatestRecordings=await db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series).Where(x=>x.IsPublished && !x.IsLive && (x.VideoRecordingUrl!=null || x.FacebookRecordingUrl!=null || x.YouTubeRecordingUrl!=null || x.AudioRecordingUrl!=null)).OrderByDescending(x=>x.StartsAtUtc).Take(3).ToListAsync(); }

 private static bool IsTrustedPushEndpoint(Uri endpoint)
 {
  if (endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo)) return false;
  var host = endpoint.Host.TrimEnd('.').ToLowerInvariant();
  return host == "fcm.googleapis.com" || host == "android.googleapis.com" ||
   host == "updates.push.services.mozilla.com" || host.EndsWith(".push.services.mozilla.com", StringComparison.Ordinal) ||
   host == "web.push.apple.com" || host.EndsWith(".push.apple.com", StringComparison.Ordinal) ||
   host.EndsWith(".notify.windows.com", StringComparison.Ordinal);
 }

 private static bool IsBase64UrlKey(string value) => value.Length > 20 && value.All(c =>
  c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '=');
}

public sealed record BrowserPushSubscription(string Endpoint, BrowserPushKeys? Keys);
public sealed record BrowserPushKeys(string P256dh, string Auth);
public sealed record BrowserPushUnsubscribe(string Endpoint);

