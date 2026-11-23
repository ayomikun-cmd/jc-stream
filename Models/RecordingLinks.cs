using System.Text.RegularExpressions;

namespace CovenantMedia.Models;

public static class RecordingLinks
{
    // A caption pasted after the link (how "…/share/v/abc/ 2nd Service" was saved) still parses as a URI,
    // so the whitespace check matters as much as the host check. The path must also look like a video,
    // which rejects post and photo links pasted into a recording field by mistake.
    public static bool IsFacebook(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var text = value.Trim();
        if (text.Any(char.IsWhiteSpace)) return false;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo)) return false;

        var host = uri.Host;
        var path = uri.AbsolutePath;
        var isFacebookHost = host.Equals("facebook.com", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".facebook.com", StringComparison.OrdinalIgnoreCase);
        if (!isFacebookHost && !host.Equals("fb.watch", StringComparison.OrdinalIgnoreCase)) return false;

        return path.Contains("/videos/", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/reel/", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/share/v/", StringComparison.OrdinalIgnoreCase)
            || path.Contains("/v/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/watch", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsDirectVideoFile(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
        return Path.GetExtension(uri.AbsolutePath).ToLowerInvariant() is ".mp4" or ".webm" or ".m3u8";
    }

    // Admins paste links straight from the Facebook or YouTube share sheet, which sometimes carries a caption
    // after the link ("https://…/videos/123/ 2nd service"). Keep the URL part only.
    public static string Clean(string? value)
    {
        var text = value?.Trim() ?? "";
        var space = text.IndexOfAny([' ', '\t', '\r', '\n']);
        return space > 0 ? text[..space] : text;
    }

    // Returns the link and the platform it plays on: "facebook", "youtube", "file", or "" when unsupported.
    public static (string Url, string Platform) Identify(string? value)
    {
        var url = Clean(value);
        if (url.Length == 0) return ("", "");
        if (IsFacebook(url)) return (url, "facebook");
        if (YouTubeEmbedUrl(url) is not null) return (url, "youtube");
        if (IsDirectVideoFile(url)) return (url, "file");
        return (url, "");
    }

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
        return id is not null && Regex.IsMatch(id, "^[A-Za-z0-9_-]{6,20}$") ? $"https://www.youtube-nocookie.com/embed/{id}" : null;
    }
}
