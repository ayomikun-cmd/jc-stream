using System.Net;
using System.Text.Json;
using CovenantMedia.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WebPush;

namespace CovenantMedia.Services;

public sealed class LivePushOptions
{
 public const string SectionName = "WebPush";
 public string PublicKey { get; set; } = "";
 public string PrivateKey { get; set; } = "";
 public string Subject { get; set; } = "mailto:rccgjesuscovenant@yahoo.com";
}

/// <summary>Sends a short live alert to visitors who opted in on this device.</summary>
public sealed class LivePushNotificationService(MediaDbContext db, IOptions<LivePushOptions> options, ILogger<LivePushNotificationService> logger)
{
 public bool IsConfigured
 {
  get
  {
   var value = options.Value;
   return !string.IsNullOrWhiteSpace(value.PublicKey) && !string.IsNullOrWhiteSpace(value.PrivateKey) &&
    Uri.TryCreate(value.Subject, UriKind.Absolute, out var subject) &&
    (subject.Scheme == Uri.UriSchemeHttps || subject.Scheme == "mailto");
  }
 }

 public Task NotifyLiveAsync(string title, CancellationToken cancellationToken = default) => BroadcastAsync(
  "RCCG Jesus Covenant is live",
  string.IsNullOrWhiteSpace(title) ? "Join the service now." : $"{title} · Join the service now.",
  "/Live/Watch", "rccgjc-live-service", cancellationToken);

 /// <summary>A replay went live on the site, so subscribers get one tap straight to that message.</summary>
 public Task NotifyReplayAsync(string title, string url, CancellationToken cancellationToken = default) => BroadcastAsync(
  "A new message is in the archive",
  string.IsNullOrWhiteSpace(title) ? "Watch or listen to the latest message." : $"“{title}” is now available to watch or listen.",
  url, "rccgjc-replay", cancellationToken);

 private async Task BroadcastAsync(string title, string body, string url, string tag, CancellationToken cancellationToken)
 {
  if (!IsConfigured)
  {
   logger.LogWarning("Push notification was skipped because WebPush VAPID keys are not configured.");
   return;
  }

  var vapid = new VapidDetails(options.Value.Subject, options.Value.PublicKey, options.Value.PrivateKey);
  var subscriptions = await db.PushSubscriptions.AsNoTracking().ToListAsync(cancellationToken);
  var expired = new List<int>();
  var client = new WebPushClient();
  var payload = JsonSerializer.Serialize(new { title, body, url, tag });

  foreach (var record in subscriptions)
  {
   try
   {
    await client.SendNotificationAsync(new PushSubscription(record.Endpoint, record.P256dh, record.Auth), payload, vapid, cancellationToken);
   }
   catch (WebPushException ex) when (ex.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
   {
    expired.Add(record.Id);
   }
   catch (WebPushException ex)
   {
    // Do not log exception messages: a push provider may include subscription URLs.
    logger.LogWarning("Could not deliver a live push alert to one browser subscription (HTTP {StatusCode}).", ex.StatusCode);
   }
   catch (Exception ex)
   {
    // One unavailable browser must not prevent alerts from reaching the others.
    logger.LogWarning("Could not deliver a live push alert to one browser subscription ({ExceptionType}).", ex.GetType().Name);
   }
  }

  if (expired.Count > 0)
  {
   var stale = await db.PushSubscriptions.Where(x => expired.Contains(x.Id)).ToListAsync(cancellationToken);
   db.PushSubscriptions.RemoveRange(stale);
   await db.SaveChangesAsync(cancellationToken);
  }
 }
}
