using Microsoft.Extensions.Caching.Memory;

namespace CovenantMedia.Services;

/// <summary>
/// Checks that the church-wide audio mount is actually answering before Listen Live offers a player for it.
/// A live stream never finishes, so the probe waits only for the response headers and then disconnects.
/// Results are cached briefly: a page view must not wait on the network every time, yet a mount that starts
/// or stops is noticed within <see cref="CacheDuration"/>.
/// </summary>
public sealed class ChurchAudioProbe(HttpClient client, IMemoryCache cache)
{
 private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

 public async Task<bool> IsAnsweringAsync(string? url, CancellationToken cancellationToken = default)
 {
  if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;

  var key = "church-audio:" + uri.AbsoluteUri;
  if (cache.TryGetValue(key, out bool cached)) return cached;

  var answering = false;
  try
  {
   using var request = new HttpRequestMessage(HttpMethod.Get, uri);
   using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
   // An audio mount answers with audio or an HLS playlist. A text/html reply is a parked domain or an error
   // page sitting where the stream should be, so it does not count as audio.
   answering = response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType is not "text/html";
  }
  catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
  {
   // Refused connection, DNS failure, TLS error and timeout all mean the mount is not answering.
  }

  // A cancelled request says nothing about the mount, so it is not cached.
  if (!cancellationToken.IsCancellationRequested) cache.Set(key, answering, CacheDuration);
  return answering;
 }
}
