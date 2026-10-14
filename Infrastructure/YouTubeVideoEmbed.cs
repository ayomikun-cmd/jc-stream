using System.Text.RegularExpressions;

namespace CovenantMedia.Infrastructure;

/// <summary>Converts approved YouTube watch/live URLs into privacy-enhanced embed URLs.</summary>
public static partial class YouTubeVideoEmbed
{
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com", "www.youtube.com", "m.youtube.com", "youtube-nocookie.com", "www.youtube-nocookie.com", "youtu.be"
    };

    public static string? TryGetEmbedUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !AllowedHosts.Contains(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)) return null;

        string? videoId = null;
        if (uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
            videoId = uri.AbsolutePath.Trim('/').Split('/').FirstOrDefault();
        else
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length > 1 && segments[0] is "embed" or "live" or "shorts") videoId = segments[1];
            else if (segments.Length == 1 && segments[0] == "watch")
                videoId = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => part.Split('=', 2))
                    .FirstOrDefault(pair => pair.Length == 2 && pair[0] == "v")?[1];
        }

        return videoId is not null && VideoIdPattern().IsMatch(videoId)
            ? $"https://www.youtube-nocookie.com/embed/{videoId}" : null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant)]
    private static partial Regex VideoIdPattern();
}
