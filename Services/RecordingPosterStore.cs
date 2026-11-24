using System.Text.RegularExpressions;

namespace CovenantMedia.Services;

/// <summary>
/// Saves a replay poster frame under wwwroot/images/messages so the site owns the picture. Facebook's poster
/// URLs are signed and expire, so linking to them would leave the archive with broken images.
/// </summary>
public class RecordingPosterStore(IWebHostEnvironment environment, ImageOptimizer images)
{
    public const string UrlPrefix = "/images/messages/";

    /// <summary>Writes the image and returns its public path, or null when the bytes are not a usable image.</summary>
    public string? Save(byte[] bytes, string? contentType, string title)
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

        var folder = Path.Combine(environment.WebRootPath, "images", "messages");
        Directory.CreateDirectory(folder);
        var name = $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Slug(title)}";
        var path = Path.Combine(folder, name + extension);
        for (var copy = 2; File.Exists(path); copy++) path = Path.Combine(folder, $"{name}-{copy}{extension}");
        File.WriteAllBytes(path, bytes);
        return UrlPrefix + Path.GetFileName(path);
    }

    /// <summary>Removes a poster this site saved earlier, never a committed /images file it did not create.</summary>
    public void Delete(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(UrlPrefix, StringComparison.Ordinal)) return;
        var name = Path.GetFileName(url);
        if (name.Length == 0 || name.Contains("..", StringComparison.Ordinal)) return;
        var path = Path.Combine(environment.WebRootPath, "images", "messages", name);
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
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
