using System.Text.RegularExpressions;

namespace CovenantMedia.Services;

/// <summary>
/// Saves a replay poster frame into the media store so the site owns the picture; Facebook's poster URLs are
/// signed and expire, so linking to them would leave the archive with broken images. The public URL shape
/// (/images/messages/…) is unchanged, and /images/messages/{file} serves the stored bytes.
/// </summary>
public class RecordingPosterStore(IMediaStorage storage, ImageOptimizer images)
{
    public const string UrlPrefix = "/images/messages/";

    /// <summary>Stores the image and returns its public path, or null when the bytes are not a usable image.</summary>
    public async Task<string?> SaveAsync(byte[] bytes, string? contentType, string title, CancellationToken token = default)
    {
        var extension = ExtensionFor(bytes, contentType);
        if (extension is null || bytes.Length == 0) return null;
        // A poster is only ever a card-sized picture; a 4 MB Facebook JPEG becomes a small WebP.
        if (extension is ".jpg" or ".png")
        {
            using var source = new MemoryStream(bytes);
            var webp = images.ToWebp(source, 1280);
            if (webp is not null) { bytes = webp; extension = ".webp"; }
        }

        var name = $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Slug(title)}{extension}";
        if (await storage.ExistsAsync(MediaKeys.Posters + name, token))
            name = $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Slug(title)}-{Guid.NewGuid().ToString("N")[..6]}{extension}";
        await storage.PutAsync(MediaKeys.Posters + name, bytes, MediaKeys.ContentType(name), token);
        return UrlPrefix + name;
    }

    /// <summary>Removes a poster this site saved earlier, never a committed /images file it did not create.</summary>
    public Task DeleteAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(UrlPrefix, StringComparison.Ordinal)) return Task.CompletedTask;
        var name = Path.GetFileName(url);
        if (name.Length == 0 || name.Contains("..", StringComparison.Ordinal)) return Task.CompletedTask;
        return storage.DeleteAsync(MediaKeys.Posters + name);
    }

    public async Task<Stream?> OpenAsync(string file, CancellationToken token = default)
    {
        var name = Path.GetFileName(file);
        return name.Length == 0 || name.Contains("..", StringComparison.Ordinal)
            ? null
            : await storage.OpenAsync(MediaKeys.Posters + name, token);
    }

    private static string? ExtensionFor(byte[] bytes, string? contentType)
    {
        // Sniff the first bytes: the content type some CDNs send for Facebook posters is unreliable.
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return ".png";
        if (bytes.Length >= 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F') return ".webp";
        return contentType?.ToLowerInvariant() switch
        {
            "image/jpeg" or "image/jpg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => null
        };
    }

    private static string Slug(string title)
    {
        var text = (title ?? "").ToLowerInvariant();
        text = Regex.Replace(text, "[^a-z0-9]+", "-").Trim('-');
        if (text.Length > 48) text = text[..48].Trim('-');
        return text.Length == 0 ? "replay" : text;
    }
}
