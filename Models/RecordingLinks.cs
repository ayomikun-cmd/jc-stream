namespace CovenantMedia.Models;
public static class RecordingLinks
{
 public static bool IsFacebook(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && (uri.Host.Equals("facebook.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".facebook.com", StringComparison.OrdinalIgnoreCase) || uri.Host.Equals("fb.watch", StringComparison.OrdinalIgnoreCase));
 public static string? YouTubeEmbedUrl(string? value)
 {
  if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.IsNullOrEmpty(uri.UserInfo)) return null;
  var host = uri.Host.ToLowerInvariant(); string? id = null;
  if (host is "youtu.be") id = uri.AbsolutePath.Trim('/').Split('/').FirstOrDefault();
  else if (host == "youtube.com" || host.EndsWith(".youtube.com") || host == "youtube-nocookie.com" || host.EndsWith(".youtube-nocookie.com"))
  {
   var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
   if (uri.AbsolutePath == "/watch") id = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query).TryGetValue("v", out var v) ? v.ToString() : null;
   else if (parts.Length >= 2 && parts[0] is "embed" or "shorts" or "live") id = parts[1];
  }
  return id is not null && System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9_-]{6,20}$") ? $"https://www.youtube-nocookie.com/embed/{id}" : null;
 }
}
