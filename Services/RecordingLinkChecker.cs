using CovenantMedia.Models;
using System.Text.RegularExpressions;

namespace CovenantMedia.Services;

/// <summary>Status of one recording link: "ok", "dead" (the video is gone) or "unknown" (could not tell).</summary>
public sealed record RecordingCheck(string Status, string Note)
{
    public bool Ok => Status == "ok";
    public bool Dead => Status == "dead";
}

/// <summary>
/// Tests that a public recording link still plays. A deleted or private video returns a definite answer and is
/// marked dead; a network problem or a blocked request is only "unknown", so a flaky host never hides a good
/// replay from the message page.
/// </summary>
public class RecordingLinkChecker(HttpClient http)
{
    private static readonly string[] RemovedPhrases =
    [
        "this content isn't available",
        "this content is no longer available",
        "the link you followed may be broken",
        "video unavailable",
        "video isn't available",
        "content not found"
    ];

    public async Task<RecordingCheck> CheckAsync(string url, CancellationToken cancellationToken)
    {
        if (RecordingLinks.YouTubeEmbedUrl(url) is not null) return await YouTubeAsync(url, cancellationToken);
        if (RecordingLinks.IsFacebook(url)) return await FacebookAsync(url, cancellationToken);
        if (RecordingLinks.IsDirectVideoFile(url)) return await FileAsync(url, cancellationToken);
        return new RecordingCheck("unknown", "This is not a YouTube, Facebook or direct video link.");
    }

    private async Task<RecordingCheck> YouTubeAsync(string url, CancellationToken cancellationToken)
    {
        var embed = RecordingLinks.YouTubeEmbedUrl(url)!;
        var id = embed.TrimEnd('/').Split('/').Last();
        var oembed = "https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + id);
        try
        {
            using var response = await http.GetAsync(oembed, cancellationToken);
            if (response.IsSuccessStatusCode) return new RecordingCheck("ok", "YouTube plays this video.");
            if ((int)response.StatusCode is 400 or 404)
                return new RecordingCheck("dead", "YouTube says this video is unavailable. It may have been removed or made private.");
            if ((int)response.StatusCode is 401 or 403)
                return new RecordingCheck("unknown", "YouTube did not allow the website to verify this video. It may still play directly on YouTube, so open the link before removing it.");
            return new RecordingCheck("unknown", $"YouTube answered with HTTP {(int)response.StatusCode}.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new RecordingCheck("unknown", "YouTube could not be reached from the church website.");
        }
    }

    private async Task<RecordingCheck> FacebookAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", ReplayMetadataFetcher.UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml");
            request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            if ((int)response.StatusCode is 404 or 410)
                return new RecordingCheck("dead", "Facebook says this video no longer exists.");

            var html = await ReadLimitedAsync(response.Content, 600_000, cancellationToken);
            var title = ReplayMetadataFetcher.MetaContent(html, "og:title");
            if (!string.IsNullOrWhiteSpace(title)) return new RecordingCheck("ok", "Facebook returns this video.");

            var lower = html.ToLowerInvariant();
            if (RemovedPhrases.Any(lower.Contains))
                return new RecordingCheck("dead", "Facebook shows \"content isn't available\" for this link.");

            return new RecordingCheck("unknown", "Facebook did not show the video details. The post may need a signed-in viewer, or the check was blocked.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new RecordingCheck("unknown", "Facebook could not be reached from the church website.");
        }
    }

    private async Task<RecordingCheck> FileAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var head = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await http.SendAsync(head, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if ((int)response.StatusCode is 404 or 410) return new RecordingCheck("dead", "The video file no longer exists on its host.");
            if (response.IsSuccessStatusCode || (int)response.StatusCode == 405) return new RecordingCheck("ok", "The video file answered.");
            return new RecordingCheck("unknown", $"The file host answered with HTTP {(int)response.StatusCode}.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new RecordingCheck("unknown", "The video file host could not be reached.");
        }
    }

    private static async Task<string> ReadLimitedAsync(HttpContent content, int maxChars, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);
        var builder = new System.Text.StringBuilder();
        var chunk = new char[8192];
        int read;
        while (builder.Length < maxChars && (read = await reader.ReadAsync(chunk, cancellationToken)) > 0)
            builder.Append(chunk, 0, read);
        return builder.ToString();
    }
}
