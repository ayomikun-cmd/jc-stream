using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CovenantMedia.Services;

/// <summary>
/// Where uploaded files live. On the Vercel container the disk is thrown away when the site scales to zero,
/// so production keeps them in Vercel Blob; a local run and the shared host keep them in App_Data and wwwroot
/// exactly as before. Keys are always "folder/file" with a flat file name, never a path from a visitor.
/// </summary>
public interface IMediaStorage
{
    /// <summary>True when files outlive this process (Vercel Blob).</summary>
    bool IsRemote { get; }
    /// <summary>True when uploads and deletes are available.</summary>
    bool CanWrite { get; }
    /// <summary>True when a backup can enumerate every stored file.</summary>
    bool CanList { get; }
    Task PutAsync(string key, byte[] bytes, string contentType, CancellationToken token = default);
    /// <summary>For a large upload (a sermon MP3) that must not be held in memory.</summary>
    Task PutStreamAsync(string key, Stream content, string contentType, CancellationToken token = default);
    Task<Stream?> OpenAsync(string key, CancellationToken token = default);
    /// <summary>
    /// A byte range of a stored file, for a player that seeks. A blob is fetched with a Range request so a seek
    /// costs a few KB instead of the whole file; a disk file is seeked. Null when the key is missing or unreadable.
    /// </summary>
    Task<MediaSlice?> OpenRangeAsync(string key, long start, long length, CancellationToken token = default);
    Task<bool> ExistsAsync(string key, CancellationToken token = default);
    Task DeleteAsync(string key, CancellationToken token = default);
    Task<long?> LengthAsync(string key, CancellationToken token = default);
    /// <summary>Every stored file name under a folder prefix such as "gallery/".</summary>
    Task<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken token = default);
}

/// <summary>Bytes that are actually on offer: where they start, how many, and the file's size in total.</summary>
public sealed record MediaSlice(Stream Content, long Start, long Length, long TotalLength);

public static class MediaKeys
{
    public const string Gallery = "gallery/";
    public const string Recordings = "recordings/";
    public const string Posters = "messages/";
    public const string Events = "events/";
    public const string Inbox = "inbox/";

    /// <summary>
    /// A key is one of the known folders plus a single flat file name this site generated. Anything else is
    /// refused rather than repaired, so a key cannot name a sub-path, a parent directory or another folder.
    /// </summary>
    public static string Normalize(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Invalid media key.", nameof(key));
        var prefix = FolderOf(key);
        var name = key[prefix.Length..];
        if (name.Length == 0
            || name.Contains('/', StringComparison.Ordinal)
            || name.Contains('\\', StringComparison.Ordinal)
            || name.Contains("..", StringComparison.Ordinal)
            || name != name.Trim())
            throw new ArgumentException("Invalid media key.", nameof(key));
        return prefix + name;
    }

    private static string FolderOf(string key) =>
        key.StartsWith(Gallery, StringComparison.Ordinal) ? Gallery
        : key.StartsWith(Recordings, StringComparison.Ordinal) ? Recordings
        : key.StartsWith(Posters, StringComparison.Ordinal) ? Posters
        : key.StartsWith(Events, StringComparison.Ordinal) ? Events
        : key.StartsWith(Inbox, StringComparison.Ordinal) ? Inbox
        : throw new ArgumentException("Unknown media folder.", nameof(key));

    public static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        ".mp3" => "audio/mpeg",
        ".mp4" => "video/mp4",
        ".m3u8" => "application/vnd.apple.mpegurl",
        _ => "image/jpeg"
    };
}

/// <summary>Files on this machine: App_Data/Gallery, App_Data/recordings, wwwroot/images/messages, the social inbox.</summary>
public sealed class DiskMediaStorage(IWebHostEnvironment environment) : IMediaStorage
{
    public bool IsRemote => false;
    public bool CanWrite => true;
    public bool CanList => true;

    private string FolderFor(string key) => key.StartsWith(MediaKeys.Gallery, StringComparison.Ordinal)
        ? Path.Combine(environment.ContentRootPath, "App_Data", "Gallery")
        : key.StartsWith(MediaKeys.Recordings, StringComparison.Ordinal)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "recordings")
            : key.StartsWith(MediaKeys.Posters, StringComparison.Ordinal)
                ? Path.Combine(environment.WebRootPath, "images", "messages")
                : key.StartsWith(MediaKeys.Inbox, StringComparison.Ordinal)
                    ? Path.Combine(environment.ContentRootPath, "App_Data", "SocialInbox")
                    : Path.Combine(environment.ContentRootPath, "App_Data", "media");

    private string PathFor(string key) => Path.Combine(FolderFor(key), Path.GetFileName(key));

    public async Task PutAsync(string key, byte[] bytes, string contentType, CancellationToken token = default)
    {
        var path = PathFor(MediaKeys.Normalize(key));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, bytes, token);
    }

    public async Task PutStreamAsync(string key, Stream content, string contentType, CancellationToken token = default)
    {
        // Written under a .part name and renamed at the end, so a dropped connection never leaves a half MP3.
        var path = PathFor(MediaKeys.Normalize(key));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var part = path + ".part";
        try
        {
            await using (var write = File.Create(part))
                await content.CopyToAsync(write, 81920, token);
            File.Move(part, path, true);
        }
        catch
        {
            try { if (File.Exists(part)) File.Delete(part); } catch (IOException) { }
            throw;
        }
    }

    public Task<Stream?> OpenAsync(string key, CancellationToken token = default)
    {
        var path = PathFor(MediaKeys.Normalize(key));
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous)
            : null;
        return Task.FromResult(stream);
    }

    public Task<MediaSlice?> OpenRangeAsync(string key, long start, long length, CancellationToken token = default)
    {
        var path = PathFor(MediaKeys.Normalize(key));
        if (!File.Exists(path)) return Task.FromResult<MediaSlice?>(null);
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous);
        var total = file.Length;
        if (start < 0 || length <= 0 || start >= total) { file.Dispose(); return Task.FromResult<MediaSlice?>(null); }
        file.Seek(start, SeekOrigin.Begin);
        return Task.FromResult<MediaSlice?>(new MediaSlice(file, start, Math.Min(length, total - start), total));
    }

    public Task<bool> ExistsAsync(string key, CancellationToken token = default) => Task.FromResult(File.Exists(PathFor(MediaKeys.Normalize(key))));

    public Task DeleteAsync(string key, CancellationToken token = default)
    {
        var path = PathFor(MediaKeys.Normalize(key));
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { /* still open in a visitor's player: the row is gone either way */ }
        catch (UnauthorizedAccessException) { }
        return Task.CompletedTask;
    }

    public Task<long?> LengthAsync(string key, CancellationToken token = default)
    {
        var path = PathFor(MediaKeys.Normalize(key));
        return Task.FromResult(File.Exists(path) ? (long?)new FileInfo(path).Length : null);
    }

    public Task<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken token = default)
    {
        var folder = FolderFor(prefix);
        if (!Directory.Exists(folder)) return Task.FromResult<IReadOnlyList<string>>([]);
        var names = Directory.EnumerateFiles(folder)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .Select(name => name!)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return Task.FromResult<IReadOnlyList<string>>(names);
    }
}

/// <summary>
/// Vercel Blob. Uploads go to https://blob.vercel-storage.com and are read back through the blob's own URL, so
/// nothing depends on the container's disk. Enabled only when a Blob store is configured (BLOB_STORE_ID, or a
/// pasted BLOB_READ_WRITE_TOKEN), which Vercel sets when a Blob store is connected to the project.
/// </summary>
public sealed class VercelBlobStorage(
    IHttpClientFactory factory,
    IConfiguration configuration,
    ILogger<VercelBlobStorage> logger,
    IHttpContextAccessor? httpContext = null) : IMediaStorage
{
    private const string ClientName = "vercel-blob";
    private const string ApiVersion = "11";
    private readonly string? token = configuration["BLOB_READ_WRITE_TOKEN"];
    // A store connected to the project is identified by BLOB_STORE_ID. On Vercel the write credential is the
    // platform's own short-lived OIDC token (no exchange, no secrets): the Blob API takes it as the bearer and
    // reads the store from its own header, because the token does not name a store.
    private readonly string? storeId = ResolveStoreId(configuration);
    // Uploads must state the store's access mode: this project's store is public.
    private readonly string access = configuration["BLOB_ACCESS"] is { Length: > 0 } configuredAccess ? configuredAccess : "public";
    // Public stores serve a file straight from its key, so reading needs no credential at all. The base URL is
    // configured, or derived from the store id Vercel injects (store_XELFR… → xelfr….public.blob…).
    private readonly string? publicBase = ResolvePublicBase(configuration);

    public bool IsRemote => true;

    /// <summary>Writes and listings need a credential; reads only need the public base URL.</summary>
    public bool CanWrite => CredentialKind != "none";

    /// <summary>A backup can only enumerate every stored file when writes are available.</summary>
    public bool CanList => CanWrite;

    /// <summary>
    /// Which credential writes will use: a pasted read-write token, the platform OIDC token (per-request header,
    /// else the VERCEL_OIDC_TOKEN variable), or none. Reported by /health so a missing credential is visible.
    /// </summary>
    public string CredentialKind =>
        !string.IsNullOrWhiteSpace(token) ? "static-token"
        : OidcToken() is not null && storeId is not null ? "oidc"
        : "none";

    private static string? ResolveStoreId(IConfiguration configuration)
    {
        var store = configuration["BLOB_STORE_ID"];
        if (string.IsNullOrWhiteSpace(store)) return null;
        return store.StartsWith("store_", StringComparison.Ordinal) ? store["store_".Length..] : store;
    }

    /// <summary>
    /// The platform's OIDC token for this request. Vercel passes it in a header on function requests and also
    /// exposes it to builds as a variable; it rotates on its own, so it is read fresh on every call.
    /// </summary>
    private string? OidcToken()
    {
        var header = httpContext?.HttpContext?.Request.Headers["x-vercel-oidc-token"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(header)) return header.Trim();
        var variable = Environment.GetEnvironmentVariable("VERCEL_OIDC_TOKEN");
        return string.IsNullOrWhiteSpace(variable) ? null : variable.Trim();
    }

    private static string? ResolvePublicBase(IConfiguration configuration)
    {
        var configured = configuration["BLOB_PUBLIC_BASE_URL"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured.TrimEnd('/').Replace("https://", "", StringComparison.OrdinalIgnoreCase);
        var store = configuration["BLOB_STORE_ID"];
        if (string.IsNullOrWhiteSpace(store)) return null;
        var id = store.StartsWith("store_", StringComparison.Ordinal) ? store["store_".Length..] : store;
        return id.ToLowerInvariant() + ".public.blob.vercel-storage.com";
    }

    /// <summary>The host reads are fetched from, or null when no store is configured. Exposed for the harness.</summary>
    public string? PublicBase => publicBase;

    private string UrlFor(string key) => $"https://{publicBase}/{key}";

    private void RequireWrite(string action)
    {
        if (!CanWrite)
            throw new IOException($"Blob storage has no credential to {action}: connect the store (BLOB_STORE_ID) to the project so the platform OIDC token reaches the app, or set BLOB_READ_WRITE_TOKEN.");
    }

    private HttpClient Client()
    {
        var client = factory.CreateClient(ClientName);
        var credential = !string.IsNullOrWhiteSpace(token) ? token : OidcToken();
        if (string.IsNullOrWhiteSpace(credential))
            throw new IOException("Blob storage has no credential: neither an OIDC token nor BLOB_READ_WRITE_TOKEN is available.");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        // Only an OIDC token needs the store named beside it; a read-write token already identifies its store.
        if (string.IsNullOrWhiteSpace(token) && storeId is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("x-vercel-blob-store-id", storeId);
        client.DefaultRequestHeaders.Add("x-api-version", ApiVersion);
        return client;
    }

    /// <summary>
    /// The Blob API takes the pathname as a query parameter on the API root, not as the request path; sending
    /// it as a path is answered with "Invalid pathname".
    /// </summary>
    private static string UploadQuery(string pathname) => "/?pathname=" + Uri.EscapeDataString(pathname);

    private void AddUploadHeaders(HttpRequestMessage request, string contentType)
    {
        request.Headers.TryAddWithoutValidation("x-vercel-blob-access", access);
        // The name is generated here, so the store must not add its own suffix: a saved URL has to find it again.
        request.Headers.TryAddWithoutValidation("x-add-random-suffix", "0");
        // A key is fixed, so saving it again must replace the file. Without this the store answers "this blob
        // already exists", which would make a repeated bulk upload fail on every file it had already sent.
        request.Headers.TryAddWithoutValidation("x-allow-overwrite", "1");
        request.Headers.TryAddWithoutValidation("x-cache-control-max-age", "31536000");
        request.Headers.TryAddWithoutValidation("x-content-type", contentType);
    }

    public async Task PutAsync(string key, byte[] bytes, string contentType, CancellationToken token = default)
    {
        RequireWrite("upload a file");
        var pathname = MediaKeys.Normalize(key);
        using var request = new HttpRequestMessage(HttpMethod.Put, UploadQuery(pathname))
        {
            Content = new ByteArrayContent(bytes)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        AddUploadHeaders(request, contentType);
        using var response = await Client().SendAsync(request, token);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(token);
            logger.LogError("Vercel Blob refused {Key} ({Status}): {Body}", pathname, (int)response.StatusCode, body.Length > 300 ? body[..300] : body);
            throw new IOException($"Blob storage refused the upload ({(int)response.StatusCode}).");
        }
    }

    public async Task PutStreamAsync(string key, Stream content, string contentType, CancellationToken token = default)
    {
        RequireWrite("upload a file");
        var pathname = MediaKeys.Normalize(key);
        using var request = new HttpRequestMessage(HttpMethod.Put, UploadQuery(pathname)) { Content = new StreamContent(content) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        AddUploadHeaders(request, contentType);
        using var response = await Client().SendAsync(request, token);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(token);
            logger.LogError("Vercel Blob refused {Key} ({Status}): {Body}", pathname, (int)response.StatusCode, body.Length > 300 ? body[..300] : body);
            throw new IOException($"Blob storage refused the upload ({(int)response.StatusCode}).");
        }
    }

    /// <summary>
    /// The url for a pathname. A public store derives it from the key, so reading, checking and deleting each
    /// cost one request; only a store without a public base has to look the url up in the list endpoint.
    /// </summary>
    private async Task<string?> BlobUrlAsync(string pathname, CancellationToken token) =>
        publicBase is not null ? UrlFor(pathname) : await FindUrlAsync(pathname, token);

    public async Task<Stream?> OpenAsync(string key, CancellationToken token = default)
    {
        var url = await BlobUrlAsync(MediaKeys.Normalize(key), token);
        if (url is null) return null;
        using var client = factory.CreateClient(ClientName);
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            logger.LogWarning("Blob {Key} could not be read ({Status}).", key, (int)response.StatusCode);
            return null;
        }
        var content = await response.Content.ReadAsStreamAsync(token);
        // The body is handed back wrapped: disposing the stream the caller gets also disposes this response, so a
        // poster or gallery photo read never leaves its connection to the store open.
        return new ResponseStream(content, response);
    }
    public async Task<MediaSlice?> OpenRangeAsync(string key, long start, long length, CancellationToken token = default)
    {
        var url = await BlobUrlAsync(MediaKeys.Normalize(key), token);
        if (url is null) return null;
        using var client = factory.CreateClient(ClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        // The store answers a Range request with 206 and Content-Range, so a seek transfers only those bytes.
        request.Headers.Range = new RangeHeaderValue(start, start + length - 1);
        // Not disposed here: the caller streams this response body out. Disposing would close the stream.
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            logger.LogWarning("Blob {Key} could not be read for a byte range ({Status}).", key, (int)response.StatusCode);
            return null;
        }
        var content = await response.Content.ReadAsStreamAsync(token);
        // The body is handed back wrapped, so closing the slice closes the response too: a player that seeks away
        // mid-transfer must not leave the connection to the store open.
        if (response.StatusCode == HttpStatusCode.PartialContent)
        {
            if (response.Content.Headers.ContentRange is { From: long from, To: long to } range)
                return new MediaSlice(new ResponseStream(content, response, to - from + 1), from, to - from + 1, range.Length ?? to + 1);
            // A 206 without Content-Range still starts where the range asked, so the bytes must not be skipped
            // again: skipping here would hand the player the middle of the slice, or nothing at all.
            var partial = response.Content.Headers.ContentLength ?? length;
            var partialLength = Math.Min(length, partial);
            return new MediaSlice(new ResponseStream(content, response, partialLength), start, partialLength, start + partial);
        }
        // A plain 200 means the Range header was ignored: skip to the requested start ourselves, so the player
        // never receives the beginning of the file where it asked for the middle.
        var total = response.Content.Headers.ContentLength ?? start + length;
        var skip = new byte[81920];
        for (var left = start; left > 0; )
        {
            var read = await content.ReadAsync(skip.AsMemory(0, (int)Math.Min(skip.Length, left)), token);
            if (read == 0) break;
            left -= read;
        }
        var available = Math.Max(0, Math.Min(length, total - start));
        return new MediaSlice(new ResponseStream(content, response, available), start, available, total);
    }

    /// <summary>A response body that stops at the slice and takes its HTTP response down with it once the caller
    /// is finished. Used for a byte-range slice, so a player that seeks away never leaves the connection to the
    /// store open, and for a whole-file read, whose caller closes the stream when it has sent the bytes.</summary>
    private sealed class ResponseStream(Stream content, HttpResponseMessage response, long? limit = null) : Stream
    {
        private long remaining = limit ?? long.MaxValue;
        private bool disposed;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var allowed = (int)Math.Min(count, remaining);
            if (allowed <= 0) return 0;
            var read = content.Read(buffer, offset, allowed);
            remaining -= read;
            return read;
        }
        public override int Read(Span<byte> buffer)
        {
            var allowed = (int)Math.Min(buffer.Length, remaining);
            if (allowed <= 0) return 0;
            var read = content.Read(buffer[..allowed]);
            remaining -= read;
            return read;
        }
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token)
        {
            var allowed = (int)Math.Min(count, remaining);
            if (allowed <= 0) return 0;
            var read = await content.ReadAsync(buffer.AsMemory(offset, allowed), token);
            remaining -= read;
            return read;
        }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            var allowed = (int)Math.Min(buffer.Length, remaining);
            if (allowed <= 0) return 0;
            var read = await content.ReadAsync(buffer[..allowed], token);
            remaining -= read;
            return read;
        }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            DisposeResponse();
            base.Dispose(disposing);
        }
        public override ValueTask DisposeAsync()
        {
            DisposeResponse();
            return ValueTask.CompletedTask;
        }
        private void DisposeResponse()
        {
            if (disposed) return;
            disposed = true;
            response.Dispose();
        }
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken token = default)
    {
        var pathname = MediaKeys.Normalize(key);
        if (publicBase is null) return await FindUrlAsync(pathname, token) is not null;
        try
        {
            using var client = factory.CreateClient(ClientName);
            using var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, UrlFor(pathname)), token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning("Blob check failed for {Key} ({ErrorType}).", pathname, error.GetType().Name);
            return false;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken token = default)
    {
        if (!CanWrite) return; // nothing can be deleted without a token; deleting nothing is the safe answer
        var pathname = MediaKeys.Normalize(key);
        var url = await BlobUrlAsync(pathname, token);
        if (url is null) return;
        using var response = await Client().PostAsJsonAsync("/delete", new { urls = new[] { url } }, token);
        if (!response.IsSuccessStatusCode)
            logger.LogWarning("Blob {Key} could not be deleted ({Status}).", pathname, (int)response.StatusCode);
    }

    public async Task<long?> LengthAsync(string key, CancellationToken token = default)
    {
        var pathname = MediaKeys.Normalize(key);
        if (publicBase is not null)
        {
            try
            {
                using var client = factory.CreateClient(ClientName);
                using var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, UrlFor(pathname)), token);
                return response.IsSuccessStatusCode ? response.Content.Headers.ContentLength : null;
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
            {
                logger.LogWarning("Blob size check failed for {Key} ({ErrorType}).", pathname, error.GetType().Name);
                return null;
            }
        }
        var blob = await FindAsync(pathname, token);
        return blob?.Size;
    }

    public async Task<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken token = default)
    {
        if (!CanWrite)
        {
            // Listing is an authenticated call. Without a credential the store still serves files by URL, but the
            // backup and the recover tool cannot enumerate it until one is available.
            logger.LogWarning("Blob listing needs a write credential; {Prefix} could not be listed.", prefix);
            return [];
        }
        var names = new List<string>();
        string? cursor = null;
        try
        {
            do
            {
                var query = $"/?prefix={Uri.EscapeDataString(prefix)}&limit=1000" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
                using var client = Client();
                var page = await client.GetFromJsonAsync<BlobList>(query, token);
                if (page?.Blobs is null) break;
                names.AddRange(page.Blobs.Select(blob => Path.GetFileName(blob.Pathname)).Where(name => !string.IsNullOrEmpty(name))!);
                cursor = page.HasMore ? page.Cursor : null;
            } while (cursor is not null);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning("Blob listing failed for {Prefix} ({ErrorType}).", prefix, error.GetType().Name);
        }
        return names.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private async Task<string?> FindUrlAsync(string pathname, CancellationToken token)
    {
        var blob = await FindAsync(pathname, token);
        return blob?.Url;
    }

    /// <summary>The blob metadata for one pathname, or null. The list endpoint is the only lookup the API offers.</summary>
    private async Task<BlobItem?> FindAsync(string pathname, CancellationToken token)
    {
        try
        {
            using var client = Client();
            var page = await client.GetFromJsonAsync<BlobList>($"/?prefix={Uri.EscapeDataString(pathname)}&limit=100", token);
            return page?.Blobs?.FirstOrDefault(blob => string.Equals(blob.Pathname, pathname, StringComparison.Ordinal));
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning("Blob lookup failed for {Key} ({ErrorType}).", pathname, error.GetType().Name);
            return null;
        }
    }

    private sealed record BlobList(List<BlobItem>? Blobs, bool HasMore, string? Cursor);
    private sealed record BlobItem(string Url, string Pathname, long Size);
}

public static class MediaStorageRegistration
{
    /// <summary>
    /// Blob when the token is configured, disk otherwise. A missing token must never break the site: the disk
    /// path is exactly what the app did before, so a deploy without the store still uploads and serves files.
    /// </summary>
    public static IServiceCollection AddMediaStorage(this IServiceCollection services, IConfiguration configuration)
    {
        // A public store can be read with no credential at all, which is what makes the imported photos and
        // recordings load even before a write token is added.
        if (!string.IsNullOrWhiteSpace(configuration["BLOB_READ_WRITE_TOKEN"])
            || !string.IsNullOrWhiteSpace(configuration["BLOB_PUBLIC_BASE_URL"])
            || !string.IsNullOrWhiteSpace(configuration["BLOB_STORE_ID"]))
        {
            // Writes use the platform OIDC token when no read-write token is configured, and that token
            // arrives on the current request.
            services.AddHttpContextAccessor();
            services.AddHttpClient(VercelBlobStorageClient, client =>
            {
                client.BaseAddress = new Uri("https://blob.vercel-storage.com");
                client.Timeout = TimeSpan.FromMinutes(5);
            });
            services.AddSingleton<IMediaStorage, VercelBlobStorage>();
        }
        else
        {
            services.AddSingleton<IMediaStorage, DiskMediaStorage>();
        }
        return services;
    }

    public const string VercelBlobStorageClient = "vercel-blob";
}
