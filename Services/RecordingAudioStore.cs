using System.Text.RegularExpressions;
namespace CovenantMedia.Services;

// Sermon audio uploaded from the admin service form. It goes to the media store (Vercel Blob in production,
// App_Data/recordings locally) rather than wwwroot, because a deploy replaces wwwroot and a container's disk is
// discarded when it scales to zero. Visitors still hear it through the /recordings/{file} endpoint below.
public sealed class RecordingAudioStore(IMediaStorage storage)
{
    public const long MaxBytes = 100L * 1024 * 1024;
    // Room for the multipart wrapper around the file itself.
    public const long UploadLimitBytes = MaxBytes + 4L * 1024 * 1024;
    public const string UrlPrefix = "/recordings/";
    // Names are generated here, so a URL may only ever be one flat file name: no folders, no traversal.
    private static readonly Regex ManagedUrl = new(@"/recordings/(?<name>[A-Za-z0-9_-]{1,80}\.mp3)$", RegexOptions.Compiled);

    public bool IsSupported(IFormFile file) =>
        file.Length > 0 && Path.GetExtension(file.FileName).Equals(".mp3", StringComparison.OrdinalIgnoreCase);

    // True only for a URL this store produced, so replacing a service's audio never deletes an external file.
    public bool IsManaged(string? url) => url is not null && ManagedUrl.IsMatch(url);

    /// <summary>The storage key for a URL this store produced, or null for any other link.</summary>
    public string? KeyFor(string? url)
    {
        var match = url is null ? Match.Empty : ManagedUrl.Match(url);
        return match.Success ? MediaKeys.Recordings + match.Groups["name"].Value : null;
    }

    public async Task<Stream?> OpenAsync(string? url, CancellationToken token = default)
    {
        var key = KeyFor(url);
        return key is null ? null : await storage.OpenAsync(key, token);
    }

    /// <summary>Just the bytes a player asked for; see IMediaStorage.OpenRangeAsync.</summary>
    public Task<MediaSlice?> OpenRangeAsync(string? url, long start, long length, CancellationToken token = default)
    {
        var key = KeyFor(url);
        return key is null ? Task.FromResult<MediaSlice?>(null) : storage.OpenRangeAsync(key, start, length, token);
    }

    public async Task<long?> LengthAsync(string? url, CancellationToken token = default)
    {
        var key = KeyFor(url);
        return key is null ? null : await storage.LengthAsync(key, token);
    }

    // The upload is streamed under a temporary name and only gets its playable name once every byte has
    // arrived, so an interrupted upload can never leave a truncated MP3 that a visitor could open.
    public async Task<string> SaveAsync(IFormFile file, string? title, CancellationToken token)
    {
        // The random suffix keeps two services with the same title from overwriting each other.
        var name = Slug(title) + "-" + Guid.NewGuid().ToString("N")[..8] + ".mp3";
        await using var source = file.OpenReadStream();
        await storage.PutStreamAsync(MediaKeys.Recordings + name, source, "audio/mpeg", token);
        return UrlPrefix + name;
    }

    public Task DeleteAsync(string? url) => KeyFor(url) is { } key ? storage.DeleteAsync(key) : Task.CompletedTask;

    private static string Slug(string? text)
    {
        var cleaned = Regex.Replace((text ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (cleaned.Length > 60) cleaned = cleaned[..60].Trim('-');
        return cleaned.Length == 0 ? "service" : cleaned;
    }
}
