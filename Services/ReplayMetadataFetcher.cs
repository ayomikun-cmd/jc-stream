using CovenantMedia.Models;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CovenantMedia.Services;

/// <summary>What the site could learn about a pasted replay link.</summary>
public sealed class ReplayMetadata
{
    public string? Title { get; init; }
    public string? PosterUrl { get; init; }
    public byte[]? Poster { get; init; }
    public string? PosterContentType { get; init; }
    /// <summary>Set when the link itself could not be read (private, removed, or blocked).</summary>
    public string? Error { get; init; }
    /// <summary>Set when the video was found but its poster frame could not be downloaded.</summary>
    public string? PosterError { get; init; }
}

/// <summary>
/// Reads the public title and poster frame of a Facebook or YouTube video so the admin never has to type
/// either. Nothing is stored here: the caller decides whether to attach the link and save the poster.
/// </summary>
public class ReplayMetadataFetcher(HttpClient http)
{
    public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36";
    public const int MaxPosterBytes = 10 * 1024 * 1024;

    public async Task<ReplayMetadata> FetchAsync(string url, CancellationToken cancellationToken)
    {
        if (RecordingLinks.YouTubeEmbedUrl(url) is not null) return await YouTubeAsync(url, cancellationToken);
        if (RecordingLinks.IsFacebook(url)) return await FacebookAsync(url, cancellationToken);
        return new ReplayMetadata { Error = "Only YouTube and Facebook video links can be read automatically." };
    }

    private async Task<ReplayMetadata> YouTubeAsync(string url, CancellationToken cancellationToken)
    {
        // The public oEmbed endpoint answers without an API key and returns the video's own title and poster.
        var embed = RecordingLinks.YouTubeEmbedUrl(url)!;
        var id = embed.TrimEnd('/').Split('/').Last();
        var oembed = "https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + id);
        try
        {
            using var response = await http.GetAsync(oembed, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return await YouTubeThumbnailAsync(id, cancellationToken) ?? new ReplayMetadata
                {
                    Error = "YouTube did not return details for that link. The video may be private, removed, or not embeddable."
                };

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = json.RootElement;
            var title = root.TryGetProperty("title", out var t) ? t.GetString()?.Trim() : null;
            var poster = root.TryGetProperty("thumbnail_url", out var p) ? p.GetString() : null;
            poster ??= $"https://i.ytimg.com/vi/{id}/hqdefault.jpg";
            return await WithPosterAsync(new ReplayMetadata { Title = title, PosterUrl = poster }, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return await YouTubeThumbnailAsync(id, cancellationToken) ?? new ReplayMetadata
            {
                Error = "YouTube could not be reached from the church website just now. Paste the link and try again."
            };
        }
    }

    /// <summary>
    /// The video's own thumbnail, read straight from YouTube's picture host. YouTube answers oEmbed with 401 from
    /// some networks, and a message without a poster looks broken, so the picture is still taken when possible.
    /// The title is left empty: the title on the service is kept rather than replaced with a guess.
    /// </summary>
    private async Task<ReplayMetadata?> YouTubeThumbnailAsync(string id, CancellationToken cancellationToken)
    {
        foreach (var size in new[] { "maxresdefault", "hqdefault" })
        {
            var metadata = await WithPosterAsync(new ReplayMetadata { PosterUrl = $"https://i.ytimg.com/vi/{id}/{size}.jpg" }, cancellationToken);
            if (metadata.Poster is { Length: > 0 }) return metadata;
        }
        return null;
    }

    private async Task<ReplayMetadata> FacebookAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml");
            request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            if ((int)response.StatusCode is 404 or 410)
                return new ReplayMetadata { Error = "Facebook says that video no longer exists. Check the link you pasted." };

            var html = await ReadLimitedAsync(response.Content, 2_000_000, cancellationToken);
            var title = MetaContent(html, "og:title");
            var poster = MetaContent(html, "og:image:secure_url") ?? MetaContent(html, "og:image");
            if (string.IsNullOrWhiteSpace(title))
                return new ReplayMetadata { Error = "Facebook did not return a title for that link. The video may be private or removed." };

            return await WithPosterAsync(new ReplayMetadata { Title = CleanTitle(title), PosterUrl = poster }, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new ReplayMetadata { Error = "Facebook could not be reached from the church website just now. Paste the link and try again." };
        }
    }

    private async Task<ReplayMetadata> WithPosterAsync(ReplayMetadata metadata, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(metadata.PosterUrl))
            return new ReplayMetadata { Title = metadata.Title, Error = metadata.Error, PosterError = "No poster image was offered." };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, metadata.PosterUrl);
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new ReplayMetadata { Title = metadata.Title, PosterUrl = metadata.PosterUrl, PosterError = "The poster image could not be downloaded." };

            var type = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (type is not null && !type.StartsWith("image/", StringComparison.Ordinal))
                return new ReplayMetadata { Title = metadata.Title, PosterUrl = metadata.PosterUrl, PosterError = "The poster link did not point at an image." };

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > MaxPosterBytes)
                    return new ReplayMetadata { Title = metadata.Title, PosterUrl = metadata.PosterUrl, PosterError = "The poster image is larger than 10 MB." };
                buffer.Write(chunk, 0, read);
            }
            if (buffer.Length == 0)
                return new ReplayMetadata { Title = metadata.Title, PosterUrl = metadata.PosterUrl, PosterError = "The poster image was empty." };

            return new ReplayMetadata
            {
                Title = metadata.Title,
                PosterUrl = metadata.PosterUrl,
                Poster = buffer.ToArray(),
                PosterContentType = type
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return new ReplayMetadata { Title = metadata.Title, PosterUrl = metadata.PosterUrl, PosterError = "The poster image could not be downloaded." };
        }
    }

    // Facebook titles arrive as "second service | Facebook" or with a stray trailing separator.
    private static string? CleanTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;
        var text = Regex.Replace(WebUtility.HtmlDecode(title).Trim(), "\\s+", " ");
        foreach (var suffix in new[] { " | Facebook", " - Facebook" })
            if (text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) text = text[..^suffix.Length].Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>Reads one meta tag's content from a page, whichever attribute order the page uses.</summary>
    public static string? MetaContent(string html, string key)
    {
        foreach (Match tag in Regex.Matches(html, "<meta\\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var name = Attribute(tag.Value, "property") ?? Attribute(tag.Value, "name");
            if (!string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) continue;
            var content = Attribute(tag.Value, "content");
            if (!string.IsNullOrWhiteSpace(content)) return WebUtility.HtmlDecode(content);
        }
        return null;
    }

    private static string? Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, "\\b" + name + "\\s*=\\s*(\"([^\"]*)\"|'([^']*)'|([^\\s>]+))", RegexOptions.IgnoreCase);
        if (!match.Success) return null;
        return match.Groups[2].Success ? match.Groups[2].Value
            : match.Groups[3].Success ? match.Groups[3].Value
            : match.Groups[4].Value;
    }

    private static async Task<string> ReadLimitedAsync(HttpContent content, int maxChars, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 8192);
        var builder = new StringBuilder();
        var chunk = new char[8192];
        int read;
        while (builder.Length < maxChars && (read = await reader.ReadAsync(chunk, cancellationToken)) > 0)
            builder.Append(chunk, 0, read);
        return builder.ToString();
    }
}
