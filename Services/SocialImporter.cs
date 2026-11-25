using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Text.Json;

namespace CovenantMedia.Services;

/// <summary>Configuration for the photo import, bound from the "SocialImport" section or its environment variables.</summary>
public sealed class SocialImportOptions
{
    public const string SectionName = "SocialImport";
    public bool Enabled { get; set; }
    public string? FacebookPageId { get; set; }
    public string? FacebookAccessToken { get; set; }
    public string? InstagramUserId { get; set; }
    public string? InstagramAccessToken { get; set; }
    public int PollMinutes { get; set; } = 180;
}

/// <summary>
/// Pulls photos from the church's Facebook Page and Instagram account through the Meta Graph API and stores
/// them for review. Nothing here writes to the gallery: the media team approves each photo on the Social
/// import admin page, and only then does it become a gallery photo.
/// </summary>
public sealed class SocialImporter(
    IHttpClientFactory httpFactory,
    IServiceScopeFactory scopes,
    IOptions<SocialImportOptions> settings,
    IWebHostEnvironment environment,
    ImageOptimizer images,
    ILogger<SocialImporter> logger)
{
    public const string ClientName = "social-import";
    private const string GraphVersion = "v21.0";
    private const int MaxPerSource = 25;
    private const long MaxBytes = 25_000_000;

    private readonly SemaphoreSlim gate = new(1, 1);
    private SocialImportOptions Options => settings.Value;

    public string InboxPath => Path.Combine(environment.ContentRootPath, "App_Data", "SocialInbox");
    public SocialImportRun? LastRun { get; private set; }
    public TimeSpan PollInterval => TimeSpan.FromMinutes(Math.Clamp(Options.PollMinutes, 5, 1440));

    /// <summary>What the admin page may show. Tokens are deliberately absent.</summary>
    public SocialImportSetup Setup()
    {
        var facebook = Connected(Options.FacebookPageId, Options.FacebookAccessToken);
        var instagram = Connected(Options.InstagramUserId, Options.InstagramAccessToken);
        return new SocialImportSetup(
            Options.Enabled,
            facebook is not null,
            instagram is not null,
            (int)PollInterval.TotalMinutes,
            facebook?.Trim() ?? "",
            instagram?.Trim() ?? "");

        // A source is usable only when both halves of its credential are present.
        static string? Connected(string? id, string? token) =>
            string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(token) ? null : id;
    }

    /// <summary>Runs one check. Returns rather than throwing: a bad token must not break the scheduled loop.</summary>
    public async Task<SocialImportRun> RunAsync(CancellationToken cancellationToken = default)
    {
        if (!await gate.WaitAsync(0, cancellationToken))
            return LastRun ?? new SocialImportRun(DateTime.UtcNow, 0, 0, 0, 0, false, "A check is already running.");

        try
        {
            return await ImportAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Record(0, 0, 0, 0, "The check was cancelled.", true);
        }
        catch (Exception error)
        {
            logger.LogError(error, "Social photo import failed.");
            return Record(0, 0, 0, 0, $"The check failed ({error.GetType().Name}).", true);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<SocialImportRun> ImportAsync(CancellationToken cancellationToken)
    {
        var setup = Setup();
        if (!setup.Enabled) return Record(0, 0, 0, 0, "Automatic photo import is switched off.");
        if (!setup.FacebookReady && !setup.InstagramReady)
            return Record(0, 0, 0, 0, "Add a page id and access token before photos can be collected.");

        var (candidates, problems) = await CollectAsync(setup, cancellationToken);
        if (candidates.Count == 0)
            return Record(0, 0, 0, 0, problems.Count > 0
                ? string.Join(" ", problems)
                : "No photos were returned by Facebook or Instagram.");

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();

        // One query marks every post already stored, rejected ones included, so nothing is downloaded twice.
        var facebookIds = candidates.Where(x => x.Source == SocialImportSource.Facebook).Select(x => x.ExternalId).ToList();
        var instagramIds = candidates.Where(x => x.Source == SocialImportSource.Instagram).Select(x => x.ExternalId).ToList();
        var seen = (await db.SocialImportPhotos.AsNoTracking()
                .Where(x => facebookIds.Contains(x.ExternalId) || instagramIds.Contains(x.ExternalId))
                .Select(x => new { x.Source, x.ExternalId })
                .ToListAsync(cancellationToken))
            .Select(x => (x.Source, x.ExternalId))
            .ToHashSet();

        Directory.CreateDirectory(InboxPath);
        var downloaded = new List<string>();
        int added = 0, known = 0, failed = 0;
        foreach (var candidate in candidates)
        {
            // Add() is false for a post already stored and for a duplicate inside this batch.
            if (!seen.Add((candidate.Source, candidate.ExternalId))) { known++; continue; }

            var file = await DownloadAsync(candidate.ImageUrl, cancellationToken);
            if (file is null) { failed++; continue; }

            downloaded.Add(file);
            db.SocialImportPhotos.Add(new SocialImportPhoto
            {
                Source = candidate.Source,
                ExternalId = candidate.ExternalId,
                Caption = Clip(candidate.Caption, 1000),
                Permalink = Clip(candidate.Permalink, 500),
                PostedUtc = candidate.PostedUtc,
                File = file
            });
            added++;
        }

        if (added > 0)
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // The rows were refused, so the downloads must not be left behind in the inbox.
                foreach (var file in downloaded) TryDelete(Path.Combine(InboxPath, file));
                throw;
            }
        }

        var note = problems.Count > 0 ? string.Join(" ", problems)
            : added > 0 ? $"Added {added} photo(s) for review."
            : failed > 0 ? $"No new photos; {failed} could not be downloaded."
            : "No new photos; everything found has already been reviewed.";
        return Record(candidates.Count, added, known, failed, Clip(note, 400) ?? "");
    }

    private SocialImportRun Record(int found, int added, int known, int failed, string note, bool failedRun = false)
    {
        LastRun = new SocialImportRun(DateTime.UtcNow, found, added, known, failed, failedRun, note);
        return LastRun;
    }

    /// <summary>Reads both pages. One page failing is reported in the note while the other still imports.</summary>
    private async Task<(List<Candidate> Candidates, List<string> Problems)> CollectAsync(SocialImportSetup setup, CancellationToken cancellationToken)
    {
        var sources = new List<(string Label, Func<Task<List<Candidate>>> Read)>();
        if (setup.FacebookReady) sources.Add(("Facebook", () => FacebookAsync(setup, cancellationToken)));
        if (setup.InstagramReady) sources.Add(("Instagram", () => InstagramAsync(setup, cancellationToken)));

        var candidates = new List<Candidate>();
        var problems = new List<string>();
        foreach (var (label, read) in sources)
        {
            try
            {
                candidates.AddRange(await read());
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                problems.Add(error.Message);
                logger.LogWarning(error, "{Source} photos could not be read.", label);
            }
        }
        return (candidates, problems);
    }

    private async Task<List<Candidate>> FacebookAsync(SocialImportSetup setup, CancellationToken cancellationToken)
    {
        var token = Options.FacebookAccessToken!.Trim();
        var url = $"https://graph.facebook.com/{GraphVersion}/{Uri.EscapeDataString(setup.FacebookPageId)}/photos"
            + $"?type=uploaded&limit={MaxPerSource}&fields=id,created_time,name,link,images"
            + $"&access_token={Uri.EscapeDataString(token)}";
        using var document = await GetJsonAsync(url, "Facebook", cancellationToken);
        return Items(document.RootElement)
            .Select(item => new
            {
                Id = Text(item, "id"),
                Image = LargestImage(item),
                Caption = Text(item, "name"),
                Link = Text(item, "link"),
                Posted = Date(Text(item, "created_time"))
            })
            .Where(x => !string.IsNullOrWhiteSpace(x.Id) && !string.IsNullOrWhiteSpace(x.Image))
            .Select(x => new Candidate(SocialImportSource.Facebook, x.Id!, x.Caption, x.Link, x.Posted, x.Image!))
            .ToList();
    }

    private async Task<List<Candidate>> InstagramAsync(SocialImportSetup setup, CancellationToken cancellationToken)
    {
        var token = Options.InstagramAccessToken!.Trim();
        var url = $"https://graph.facebook.com/{GraphVersion}/{Uri.EscapeDataString(setup.InstagramUserId)}/media"
            + $"?limit={MaxPerSource}&fields=id,caption,media_type,media_url,permalink,timestamp"
            + $"&access_token={Uri.EscapeDataString(token)}";
        using var document = await GetJsonAsync(url, "Instagram", cancellationToken);
        var results = new List<Candidate>();
        foreach (var item in Items(document.RootElement))
        {
            var id = Text(item, "id");
            if (string.IsNullOrWhiteSpace(id)) continue;
            var caption = Text(item, "caption");
            var permalink = Text(item, "permalink");
            var posted = Date(Text(item, "timestamp"));
            foreach (var (photoId, photoUrl) in await PhotosAsync(item, id!, token, cancellationToken))
                results.Add(new Candidate(SocialImportSource.Instagram, photoId, caption, permalink, posted, photoUrl));
        }
        return results;
    }

    /// <summary>One post's photos: a single image, or every image in a carousel album. Videos are skipped.</summary>
    private async Task<List<(string Id, string Url)>> PhotosAsync(JsonElement item, string id, string token, CancellationToken cancellationToken)
    {
        var photos = new List<(string Id, string Url)>();
        var type = Text(item, "media_type");
        if (type == "IMAGE")
        {
            if (Text(item, "media_url") is { } media) photos.Add((id, media));
            return photos;
        }
        if (type != "CAROUSEL_ALBUM") return photos;

        var childrenUrl = $"https://graph.facebook.com/{GraphVersion}/{Uri.EscapeDataString(id)}/children"
            + $"?fields=id,media_type,media_url&access_token={Uri.EscapeDataString(token)}";
        using var children = await GetJsonAsync(childrenUrl, "Instagram", cancellationToken);
        foreach (var child in Items(children.RootElement))
        {
            if (Text(child, "media_type") != "IMAGE") continue;
            if (Text(child, "id") is not { } childId || Text(child, "media_url") is not { } media) continue;
            photos.Add((childId, media));
        }
        return photos;
    }

    /// <summary>
    /// Downloads one photo into the inbox, re-encoded to WebP when the native image library is available, and
    /// returns the stored file name. Null means the address did not yield a usable image.
    /// </summary>
    private async Task<string?> DownloadAsync(string url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return null;

        using var response = await httpFactory.CreateClient(ClientName)
            .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        // Facebook and Instagram send the real image type; the bytes are re-encoded below anyway.
        var extension = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => null
        };
        if (!response.IsSuccessStatusCode || extension is null) return null;

        using var buffer = new MemoryStream();
        await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
        {
            var chunk = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > MaxBytes) return null;
                buffer.Write(chunk, 0, read);
            }
        }
        if (buffer.Length == 0) return null;

        buffer.Position = 0;
        var webp = images.ToWebp(buffer, 1920);
        var name = Guid.NewGuid().ToString("N") + (webp is null ? extension : ".webp");
        try
        {
            // Without the native library the original is kept as it arrived, still a usable gallery photo.
            await File.WriteAllBytesAsync(Path.Combine(InboxPath, name), webp ?? buffer.ToArray(), cancellationToken);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("A social photo could not be written to the inbox ({ErrorType}).", error.GetType().Name);
            return null;
        }
        return name;
    }

    private async Task<JsonDocument> GetJsonAsync(string url, string label, CancellationToken cancellationToken)
    {
        using var response = await httpFactory.CreateClient(ClientName).GetAsync(url, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{label} refused the request: {GraphError(body) ?? $"{(int)response.StatusCode} {response.ReasonPhrase}"}");
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"{label} returned a response that could not be read.");
        }
    }

    private static string? GraphError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var message)
                ? Clip(message.GetString(), 300)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<JsonElement> Items(JsonElement payload) =>
        payload.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray()
            : [];

    /// <summary>The widest image a post offers; the page re-encodes it to a small WebP anyway.</summary>
    private static string? LargestImage(JsonElement item) =>
        item.TryGetProperty("images", out var images) && images.ValueKind == JsonValueKind.Array
            ? images.EnumerateArray()
                .Select(image => (
                    Source: Text(image, "source"),
                    Width: image.TryGetProperty("width", out var width) && width.TryGetInt32(out var value) ? value : 0))
                .Where(x => !string.IsNullOrWhiteSpace(x.Source))
                .OrderByDescending(x => x.Width)
                .Select(x => x.Source)
                .FirstOrDefault()
            : null;

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTime Date(string? value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : DateTime.UtcNow;

    private static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim();
        return value.Length <= max ? value : value[..max];
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private sealed record Candidate(string Source, string ExternalId, string? Caption, string? Permalink, DateTime PostedUtc, string ImageUrl);
}

/// <summary>The outcome of one check, shown on the admin page and by "Check for new photos now".</summary>
public sealed record SocialImportRun(DateTime AtUtc, int Found, int Added, int AlreadyKnown, int DownloadFailures, bool Failed, string Note);

/// <summary>Setup state for the admin page; deliberately carries no access token.</summary>
public sealed record SocialImportSetup(bool Enabled, bool FacebookReady, bool InstagramReady, int PollMinutes, string FacebookPageId, string InstagramUserId);

/// <summary>
/// Checks for new page photos on a timer. The first check waits two minutes so start-up and migrations finish
/// first; every later check waits the interval in the configuration.
/// </summary>
public sealed class SocialImportWorker(SocialImporter importer, ILogger<SocialImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var run = await importer.RunAsync(stoppingToken);
                if (run.Added > 0) logger.LogInformation("Collected {Count} photo(s) from Facebook or Instagram for approval.", run.Added);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception error) { logger.LogWarning(error, "The social photo check could not run."); }

            try { await Task.Delay(importer.PollInterval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }
}
