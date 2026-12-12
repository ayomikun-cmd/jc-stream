using System.Text.RegularExpressions;

namespace CovenantMedia.Services;

/// <summary>
/// Church event flyers. They live in the media store (Vercel Blob in production), because the container's own
/// disk is thrown away when it scales to zero, and are served from /images/events/{file}. The public URL shape
/// is /images/events/…, and an older /uploads/events/… path on an event is left untouched.
/// </summary>
public class EventImageStore(IMediaStorage storage, ImageOptimizer images)
{
    public const string UrlPrefix = "/images/events/";

    /// <summary>Stores the flyer and returns its public path, or null when the file is not a usable image.</summary>
    public async Task<string?> SaveAsync(byte[] bytes, string? fileName, string title, CancellationToken token = default)
    {
        var extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp") || bytes.Length == 0) return null;
        // A flyer is read on a phone, so a 4 MB camera picture becomes a small WebP on the way in.
        if (extension != ".webp")
        {
            using var source = new MemoryStream(bytes);
            var webp = images.ToWebp(source, 1280);
            if (webp is not null) { bytes = webp; extension = ".webp"; }
        }

        var name = $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Slug(title)}{extension}";
        if (await storage.ExistsAsync(MediaKeys.Events + name, token))
            name = $"{DateTime.UtcNow:yyyyMMddHHmmss}-{Slug(title)}-{Guid.NewGuid().ToString("N")[..6]}{extension}";
        await storage.PutAsync(MediaKeys.Events + name, bytes, MediaKeys.ContentType(name), token);
        return UrlPrefix + name;
    }

    /// <summary>Removes a flyer this site saved, never a file it did not create.</summary>
    public Task DeleteAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(UrlPrefix, StringComparison.Ordinal)) return Task.CompletedTask;
        var name = Path.GetFileName(url);
        if (name.Length == 0 || name.Contains("..", StringComparison.Ordinal)) return Task.CompletedTask;
        return storage.DeleteAsync(MediaKeys.Events + name);
    }

    public async Task<Stream?> OpenAsync(string file, CancellationToken token = default)
    {
        var name = Path.GetFileName(file);
        return name.Length == 0 || name.Contains("..", StringComparison.Ordinal)
            ? null
            : await storage.OpenAsync(MediaKeys.Events + name, token);
    }

    private static string Slug(string title)
    {
        var text = (title ?? "").ToLowerInvariant();
        text = Regex.Replace(text, "[^a-z0-9]+", "-").Trim('-');
        if (text.Length > 48) text = text[..48].Trim('-');
        return text.Length == 0 ? "event" : text;
    }
}
