using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

// Exercises the real VercelBlobStorage against a stub of the Vercel Blob HTTP API. The stub is strict: it
// rejects a request whose method, path, headers or body do not match what the API expects, so a change to the
// storage class that would break in production fails here instead.

var checks = 0;
var failures = 0;

void Check(string name, bool ok, string? detail = null)
{
    checks++;
    if (!ok) failures++;
    Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name);
    if (!ok && detail is not null) Console.WriteLine("        " + detail);
}

static Dictionary<string, string> Query(string? url)
{
    var result = new Dictionary<string, string>(StringComparer.Ordinal);
    var start = url?.IndexOf('?') ?? -1;
    if (url is null || start < 0) return result;
    foreach (var pair in url[(start + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
    {
        var parts = pair.Split('=', 2);
        result[Uri.UnescapeDataString(parts[0])] = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
    }
    return result;
}

static IConfiguration Config(params (string Key, string Value)[] pairs) =>
    new ConfigurationBuilder()
        .AddInMemoryCollection(pairs.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)))
        .Build();

var token = "test_token_not_a_real_credential";
var bytes = Encoding.UTF8.GetBytes("pretend webp bytes");
// The harness must decide for itself whether a platform token exists.
Environment.SetEnvironmentVariable("VERCEL_OIDC_TOKEN", null);

// ---------------------------------------------------------------- full store: token + public base
var api = new StubBlobApi();
var store = new VercelBlobStorage(new StubFactory(api),
    Config(("BLOB_READ_WRITE_TOKEN", token), ("BLOB_STORE_ID", "store_STUBSTORE")),
    NullLogger<VercelBlobStorage>.Instance);

Check("token selects a writable store", store.CanWrite);
Check("store id gives the public base url", store.PublicBase == "stubstore.public.blob.vercel-storage.com",
    "got: " + (store.PublicBase ?? "null"));

await store.PutAsync("gallery/photo-1.webp", bytes, "image/webp");
var put = api.LastCall(HttpMethod.Put);
Check("upload PUTs the API root with the pathname as a query parameter, which is the only shape the API takes",
    put?.Url.StartsWith("https://blob.vercel-storage.com/?pathname=", StringComparison.Ordinal) == true &&
    Query(put?.Url)["pathname"] == "gallery/photo-1.webp", "got: " + put?.Url);
Check("upload states the store's access mode", put?.Headers.GetValueOrDefault("x-vercel-blob-access") == "public",
    "got: " + put?.Headers.GetValueOrDefault("x-vercel-blob-access"));
Check("upload sends the bearer token", put?.Headers.GetValueOrDefault("Authorization") == "Bearer " + token,
    "got: " + put?.Headers.GetValueOrDefault("Authorization"));
Check("upload sends x-api-version 11", put?.Headers.GetValueOrDefault("x-api-version") == "11");
Check("upload pins x-add-random-suffix 0, so the saved url still finds the file",
    put?.Headers.GetValueOrDefault("x-add-random-suffix") == "0");
Check("upload sets a one-year cache control", put?.Headers.GetValueOrDefault("x-cache-control-max-age") == "31536000");
Check("upload declares the content type twice (header and x-content-type)",
    put?.Headers.GetValueOrDefault("Content-Type") == "image/webp" &&
    put?.Headers.GetValueOrDefault("x-content-type") == "image/webp",
    "content-type: " + put?.Headers.GetValueOrDefault("Content-Type") + ", x-content-type: " + put?.Headers.GetValueOrDefault("x-content-type"));
Check("upload carries the file bytes", put?.BodyBytes == bytes.Length, "got " + put?.BodyBytes + " bytes");
Check("upload is path-qualified, never a bare file name", api.Files.ContainsKey("gallery/photo-1.webp"));

// A hostile key must not reach the store at all.
var requestsBeforeBadKeys = api.Calls.Count;
var traversalRefused = false;
try { await store.PutAsync("gallery/../../etc/passwd", bytes, "image/jpeg"); }
catch (ArgumentException) { traversalRefused = true; }
Check("a traversal key is refused before any request", traversalRefused && api.Calls.Count == requestsBeforeBadKeys);
var subpathRefused = false;
try { await store.PutAsync("gallery/sub/photo.webp", bytes, "image/webp"); }
catch (ArgumentException) { subpathRefused = true; }
Check("a key naming a sub-path is refused", subpathRefused && api.Calls.Count == requestsBeforeBadKeys);
var unknownFolder = false;
try { await store.PutAsync("secrets/key.png", bytes, "image/png"); }
catch (ArgumentException) { unknownFolder = true; }
Check("a key outside the media folders is refused before any request", unknownFolder && api.Calls.Count == requestsBeforeBadKeys);

// ---------------------------------------------------------------- streamed upload (a sermon MP3)
var sermon = new byte[3 * 1024 * 1024];
Random.Shared.NextBytes(sermon);
await store.PutStreamAsync("recordings/sermon.mp3", new MemoryStream(sermon), "audio/mpeg");
var streamPut = api.LastCall(HttpMethod.Put);
Check("streamed upload uses the same query and headers as the byte upload",
    Query(streamPut?.Url)["pathname"] == "recordings/sermon.mp3" &&
    streamPut?.Headers.GetValueOrDefault("x-add-random-suffix") == "0" &&
    streamPut?.Headers.GetValueOrDefault("Content-Type") == "audio/mpeg");
Check("streamed upload sends the whole stream, not a truncated buffer", streamPut?.BodyBytes == sermon.Length,
    "got " + streamPut?.BodyBytes + " of " + sermon.Length);

// ---------------------------------------------------------------- lookup and read
Check("exists finds the uploaded file", await store.ExistsAsync("gallery/photo-1.webp"));
var head = api.LastCall(HttpMethod.Head);
Check("exists checks the public url, not the api", head?.Url == "https://stubstore.public.blob.vercel-storage.com/gallery/photo-1.webp", "got: " + head?.Url);
Check("exists does not leak the token to the public url", head?.Headers.ContainsKey("Authorization") == false);

var readsBefore = api.DisposedBodies;
await using (var read = await store.OpenAsync("gallery/photo-1.webp"))
{
    using var buffer = new MemoryStream();
    if (read is not null) await read.CopyToAsync(buffer);
    Check("read returns the uploaded bytes unchanged", buffer.ToArray().SequenceEqual(bytes));
}
// A poster or gallery photo is a plain whole-file read, not a range: its connection to the store must go when the
// caller closes the stream, or every such read leaks one.
Check("a whole-file read disposes its response when the stream is closed",
    api.LastBody?.Disposed == true && api.DisposedBodies == readsBefore + 1,
    $"body disposed={api.LastBody?.Disposed}, count {readsBefore}->{api.DisposedBodies}");
var get = api.LastCall(HttpMethod.Get);
Check("read fetches the public url with no query string",
    get?.Url == "https://stubstore.public.blob.vercel-storage.com/gallery/photo-1.webp", "got: " + get?.Url);

Check("length reports the stored size", await store.LengthAsync("gallery/photo-1.webp") == bytes.Length);
Check("missing file reports no length", await store.LengthAsync("gallery/missing.webp") is null);
Check("missing file does not exist", await store.ExistsAsync("gallery/missing.webp") == false);
Check("missing file reads as null", await store.OpenAsync("gallery/missing.webp") is null);

// ---------------------------------------------------------------- byte ranges
// The route forwards a player's seek to the store as a Range request. Three things have to hold: the request
// asks for the right bytes, the returned slice starts where asked (even when the store answers 206 without
// Content-Range, where skipping again would return the wrong bytes or none), and closing the slice closes the
// upstream response so a seek never leaks a connection.
MediaSlice? ReadRange(string key, long start, long length) => store.OpenRangeAsync(key, start, length).GetAwaiter().GetResult();

api.RangeMode = PublicRangeMode.PartialWithHeader;
var ranged = ReadRange("gallery/photo-1.webp", 4, 5)!;
var rangeCall = api.LastCall(HttpMethod.Get);
Check("a seek asks the store for exactly those bytes",
    rangeCall?.Headers.GetValueOrDefault("Range") == "bytes=4-8", "got: " + (rangeCall?.Headers.GetValueOrDefault("Range") ?? "none"));
Check("a 206 with Content-Range reports its own start, length and total",
    ranged.Start == 4 && ranged.Length == 5 && ranged.TotalLength == bytes.Length,
    $"start={ranged.Start} length={ranged.Length} total={ranged.TotalLength}");
using (var buffer = new MemoryStream())
{
    ranged.Content.CopyTo(buffer);
    Check("the slice carries the requested bytes", buffer.ToArray().SequenceEqual(bytes[4..9]),
        "got: " + Encoding.UTF8.GetString(buffer.ToArray()));
}
var disposedBefore = api.DisposedBodies;
ranged.Content.Dispose();
Check("disposing the slice disposes the upstream response", api.LastBody?.Disposed == true && api.DisposedBodies == disposedBefore + 1,
    $"body disposed={api.LastBody?.Disposed}, count {disposedBefore}->{api.DisposedBodies}");

api.RangeMode = PublicRangeMode.PartialWithoutHeader;
var headerless = ReadRange("gallery/photo-1.webp", 4, 5)!;
using (var buffer = new MemoryStream())
{
    headerless.Content.CopyTo(buffer);
    Check("a 206 without Content-Range is not skipped a second time", buffer.ToArray().SequenceEqual(bytes[4..9]),
        "got: " + Encoding.UTF8.GetString(buffer.ToArray()));
}
Check("a 206 without Content-Range still reports a usable slice", headerless.Start == 4 && headerless.Length == 5,
    $"start={headerless.Start} length={headerless.Length}");
headerless.Content.Dispose();
Check("that slice also disposes its response", api.DisposedBodies == disposedBefore + 2,
    $"count {disposedBefore}->{api.DisposedBodies}");

api.RangeMode = PublicRangeMode.Full;
var skipped = ReadRange("gallery/photo-1.webp", 4, 5)!;
using (var buffer = new MemoryStream())
{
    skipped.Content.CopyTo(buffer);
    Check("a plain 200 is skipped to the requested start", buffer.ToArray().SequenceEqual(bytes[4..9]),
        "got: " + Encoding.UTF8.GetString(buffer.ToArray()));
}
Check("a plain 200 reports the whole file as its total", skipped.TotalLength == bytes.Length && skipped.Length == 5,
    $"total={skipped.TotalLength} length={skipped.Length}");
skipped.Content.Dispose();

// ---------------------------------------------------------------- listing
await store.PutAsync("gallery/photo-2.webp", bytes, "image/webp");
await store.PutAsync("gallery/photo-3.webp", bytes, "image/webp");
var listed = await store.ListAsync("gallery/");
var listCall = api.LastCall(HttpMethod.Get);
Check("listing returns flat file names", listed.SequenceEqual(new[] { "photo-1.webp", "photo-2.webp", "photo-3.webp" }),
    "got: " + string.Join(",", listed));
Check("listing asks for the prefix and a page limit",
    listCall?.Url.Contains("prefix=gallery%2F", StringComparison.Ordinal) == true &&
    listCall.Url.Contains("limit=1000", StringComparison.Ordinal), "got: " + listCall?.Url);

api.PageLimitOverride = 2;
api.Calls.Clear();
var paged = await store.ListAsync("gallery/");
var cursorCall = api.Calls.LastOrDefault(call => call.Url.Contains("cursor=", StringComparison.Ordinal));
Check("a multi-page listing is followed to the end", paged.Count == listed.Count, "got " + paged.Count + " of " + listed.Count);
Check("the second page is requested with the cursor", cursorCall is not null, "no cursor request was made");
api.PageLimitOverride = 0;

// ---------------------------------------------------------------- delete
api.Calls.Clear();
await store.DeleteAsync("gallery/photo-1.webp");
Check("delete costs one request, not a lookup plus a delete", api.Calls.Count == 1,
    "got " + api.Calls.Count + ": " + string.Join(", ", api.Calls.Select(call => call.Method + " " + call.Url)));
var deleteCall = api.Calls.LastOrDefault(call => call.Method == "POST");
Check("delete posts to /delete", deleteCall?.Url == "https://blob.vercel-storage.com/delete", "got: " + deleteCall?.Url);
Check("delete names the public url, which is what the API deletes by",
    deleteCall?.Body == "{\"urls\":[\"https://stubstore.public.blob.vercel-storage.com/gallery/photo-1.webp\"]}",
    "got: " + deleteCall?.Body);
Check("delete removes the file", !await store.ExistsAsync("gallery/photo-1.webp"));

// ---------------------------------------------------------------- refusals
api.RejectNextPut = true;
var refused = false;
try { await store.PutAsync("gallery/photo-9.webp", bytes, "image/webp"); }
catch (IOException) { refused = true; }
Check("a refused upload throws instead of reporting success", refused);

api.FailList = true;
var failedList = await store.ListAsync("recordings/");
Check("a failing listing degrades to an empty list rather than throwing", failedList.Count == 0);
api.FailList = false;

// ---------------------------------------------------------------- read-only store (no token yet)
var readonlyApi = new StubBlobApi();
readonlyApi.Files["gallery/kept.webp"] = bytes;
var readonlyStore = new VercelBlobStorage(new StubFactory(readonlyApi),
    Config(("BLOB_STORE_ID", "store_STUBSTORE")), NullLogger<VercelBlobStorage>.Instance);

Check("without a token the store reports itself read-only", readonlyStore.CanWrite == false);
var writeRefused = false;
try { await readonlyStore.PutAsync("gallery/new.webp", bytes, "image/webp"); }
catch (IOException) { writeRefused = true; }
Check("an upload without a token fails instead of writing to the container disk", writeRefused);
Check("the refused upload sent no request at all", readonlyApi.Calls.Count == 0);
Check("existing files still read on a read-only store", await readonlyStore.ExistsAsync("gallery/kept.webp"));
Check("existing files still report a length", await readonlyStore.LengthAsync("gallery/kept.webp") == bytes.Length);
var readonlyList = await readonlyStore.ListAsync("gallery/");
Check("a read-only store lists nothing and sends no request", readonlyList.Count == 0 && readonlyApi.Calls.All(call => call.Method != "GET" || !call.Url.Contains("prefix=", StringComparison.Ordinal)));
await readonlyStore.DeleteAsync("gallery/kept.webp");
Check("a read-only store deletes nothing (its file survives)", readonlyApi.Files.ContainsKey("gallery/kept.webp"));

// ---------------------------------------------------------------- platform OIDC credential (no pasted token)
var oidcApi = new StubBlobApi();
var oidcRequest = new DefaultHttpContext();
oidcRequest.Request.Headers["x-vercel-oidc-token"] = "oidc-token-from-platform";
var oidcStore = new VercelBlobStorage(new StubFactory(oidcApi),
    Config(("BLOB_STORE_ID", "store_STUBSTORE")), NullLogger<VercelBlobStorage>.Instance, new StubAccessor(oidcRequest));

Check("without any pasted token the store writes when the platform sends an OIDC token",
    oidcStore.CanWrite && oidcStore.CredentialKind == "oidc", "got: " + oidcStore.CredentialKind);
await oidcStore.PutAsync("gallery/oidc.webp", bytes, "image/webp");
var oidcPut = oidcApi.LastCall(HttpMethod.Put);
Check("the OIDC token is the bearer",
    oidcPut?.Headers.GetValueOrDefault("Authorization") == "Bearer oidc-token-from-platform",
    "got: " + oidcPut?.Headers.GetValueOrDefault("Authorization"));
Check("the store is named beside the token, which does not carry it",
    oidcPut?.Headers.GetValueOrDefault("x-vercel-blob-store-id") == "STUBSTORE",
    "got: " + oidcPut?.Headers.GetValueOrDefault("x-vercel-blob-store-id"));
Check("the OIDC upload is accepted and stored", oidcApi.Files.ContainsKey("gallery/oidc.webp") && oidcPut?.Headers.GetValueOrDefault("x-api-version") == "11");
Check("an OIDC store still reads from the public url", await oidcStore.ExistsAsync("gallery/oidc.webp"));

Environment.SetEnvironmentVariable("VERCEL_OIDC_TOKEN", "oidc-token-from-environment");
var envApi = new StubBlobApi();
var envStore = new VercelBlobStorage(new StubFactory(envApi), Config(("BLOB_STORE_ID", "store_STUBSTORE")),
    NullLogger<VercelBlobStorage>.Instance, new StubAccessor(new DefaultHttpContext()));
Check("the token is read from VERCEL_OIDC_TOKEN when no header arrives", envStore.CanWrite && envStore.CredentialKind == "oidc");
await envStore.PutAsync("gallery/env.webp", bytes, "image/webp");
Check("the environment token is used as the bearer",
    envApi.LastCall(HttpMethod.Put)?.Headers.GetValueOrDefault("Authorization") == "Bearer oidc-token-from-environment");
Environment.SetEnvironmentVariable("VERCEL_OIDC_TOKEN", null);

var bareStore = new VercelBlobStorage(new StubFactory(new StubBlobApi()),
    Config(("BLOB_STORE_ID", "store_STUBSTORE")), NullLogger<VercelBlobStorage>.Instance, new StubAccessor(new DefaultHttpContext()));
Check("with no OIDC token and no pasted token the store reports no credential",
    !bareStore.CanWrite && bareStore.CredentialKind == "none", "got: " + bareStore.CredentialKind);
var noCredential = false;
try { await bareStore.PutAsync("gallery/none.webp", bytes, "image/webp"); }
catch (IOException) { noCredential = true; }
Check("an upload with no credential fails loudly", noCredential);

// ---------------------------------------------------------------- the stub itself is strict
var rawClient = new HttpClient(new StubBlobApi(), disposeHandler: false) { BaseAddress = new Uri("https://blob.vercel-storage.com") };
var noSuffix = new HttpRequestMessage(HttpMethod.Put, "/gallery/x.webp") { Content = new ByteArrayContent(bytes) };
noSuffix.Content.Headers.ContentType = new("image/webp");
noSuffix.Headers.Add("Authorization", "Bearer " + token);
noSuffix.Headers.Add("x-api-version", "11");
noSuffix.Headers.Add("x-content-type", "image/webp");
noSuffix.Headers.Add("x-cache-control-max-age", "31536000");
Check("the stub rejects an upload missing x-add-random-suffix, so a shape regression cannot pass",
    (await rawClient.SendAsync(noSuffix)).StatusCode == HttpStatusCode.BadRequest);

var noTokenRequest = new HttpRequestMessage(HttpMethod.Put, "/gallery/x.webp") { Content = new ByteArrayContent(bytes) };
noTokenRequest.Headers.Add("x-api-version", "11");
Check("the stub rejects a request with no token", (await rawClient.SendAsync(noTokenRequest)).StatusCode == HttpStatusCode.Unauthorized);

Check("content type mapping is right for audio and images",
    MediaKeys.ContentType("sermon.mp3") == "audio/mpeg" &&
    MediaKeys.ContentType("photo.webp") == "image/webp" &&
    MediaKeys.ContentType("poster.png") == "image/png" &&
    MediaKeys.ContentType("photo.jpg") == "image/jpeg");

// ---------------------------------------------------------------- evidence
Console.WriteLine();
Console.WriteLine("Requests the storage class produced (first 12 of " + api.Calls.Count + "):");
foreach (var call in api.Calls.Take(12))
    Console.WriteLine($"  {call.Method,-5} {call.Url}  auth={call.Headers.ContainsKey("Authorization")}");

Console.WriteLine();
Console.WriteLine("Not proven here: the real store accepting these requests, whether the public URL actually serves");
Console.WriteLine("the bytes, and the platform limit that matters most — a Vercel Function rejects a request body over");
Console.WriteLine("4.5 MB, so a sermon MP3 cannot travel through the app's own upload request at all.");
Console.WriteLine();
Console.WriteLine($"{checks - failures}/{checks} checks passed.");
return failures == 0 ? 0 : 1;

// --------------------------------------------------------------------------- stub infrastructure

sealed class StubAccessor(HttpContext context) : IHttpContextAccessor
{
    public HttpContext? HttpContext { get; set; } = context;
}

sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false)
    {
        BaseAddress = new Uri("https://blob.vercel-storage.com"),
        Timeout = TimeSpan.FromMinutes(5)
    };
}

/// <summary>A stand-in for the Blob HTTP API. Anything it cannot vouch for comes back as an error status.</summary>
sealed class StubBlobApi : HttpMessageHandler
{
    public sealed record Call(string Method, string Url, IReadOnlyDictionary<string, string> Headers, int BodyBytes, string Body);

    public List<Call> Calls { get; } = new();
    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);
    public string PublicHost { get; } = "stubstore.public.blob.vercel-storage.com";
    public int PageLimitOverride { get; set; }
    public bool RejectNextPut { get; set; }
    public bool FailList { get; set; }
    /// <summary>How the public file url answers a Range request; the real store always sends 206 and Content-Range.</summary>
    public PublicRangeMode RangeMode { get; set; } = PublicRangeMode.Full;
    public int DisposedBodies { get; private set; }
    public ProbeContent? LastBody { get; private set; }

    public Call? LastCall(HttpMethod method) => Calls.LastOrDefault(call => call.Method == method.Method);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in request.Headers) headers[header.Key] = string.Join(",", header.Value);
        if (request.Content is not null)
            foreach (var header in request.Content.Headers) headers[header.Key] = string.Join(",", header.Value);
        Calls.Add(new Call(request.Method.Method, uri.ToString(), headers, body.Length, Encoding.UTF8.GetString(body)));

        if (string.Equals(uri.Host, PublicHost, StringComparison.OrdinalIgnoreCase)) return Public(request, uri);

        if (!headers.TryGetValue("Authorization", out var authorization) ||
            !authorization.StartsWith("Bearer ", StringComparison.Ordinal) || authorization.Length <= 8)
            return Json(HttpStatusCode.Unauthorized, "{\"error\":\"missing token\"}");
        if (!headers.TryGetValue("x-api-version", out var version) || version != "11")
            return Json(HttpStatusCode.BadRequest, "{\"error\":\"unsupported api version\"}");

        if (request.Method == HttpMethod.Put) return Put(uri, headers, body);
        if (request.Method == HttpMethod.Post && uri.AbsolutePath == "/delete") return Delete(body);
        if (request.Method == HttpMethod.Get && uri.AbsolutePath == "/") return List(uri);
        return Json(HttpStatusCode.NotFound, "{\"error\":\"no route\"}");
    }

    private HttpResponseMessage Put(Uri uri, IReadOnlyDictionary<string, string> headers, byte[] body)
    {
        if (RejectNextPut) { RejectNextPut = false; return Json(HttpStatusCode.Forbidden, "{\"error\":\"forbidden\"}"); }
        // The real API reads the pathname from the query string and refuses it as the request path.
        if (uri.AbsolutePath != "/")
            return Json(HttpStatusCode.BadRequest, "{\"error\":{\"code\":\"bad_request\",\"message\":\"Invalid pathname\"}}");
        var pathname = ParseQuery(uri.Query).GetValueOrDefault("pathname", string.Empty);
        if (pathname.Length == 0) return Json(HttpStatusCode.BadRequest, "{\"error\":\"pathname required\"}");
        if (!headers.TryGetValue("x-vercel-blob-access", out var access) || access is not ("public" or "private"))
            return Json(HttpStatusCode.BadRequest, "{\"error\":\"x-vercel-blob-access must be public or private\"}");
        if (!headers.TryGetValue("x-add-random-suffix", out var suffix) || suffix != "0")
            return Json(HttpStatusCode.BadRequest, "{\"error\":\"x-add-random-suffix must be 0 for a stable pathname\"}");
        if (!headers.TryGetValue("x-content-type", out var declared))
            return Json(HttpStatusCode.BadRequest, "{\"error\":\"x-content-type required\"}");
        if (!headers.TryGetValue("Content-Type", out var contentType) || !contentType.StartsWith(declared, StringComparison.OrdinalIgnoreCase))
            return Json(HttpStatusCode.BadRequest, "{\"error\":\"x-content-type must match the body content type\"}");
        if (!headers.ContainsKey("x-cache-control-max-age"))
            return Json(HttpStatusCode.BadRequest, "{\"error\":\"x-cache-control-max-age required\"}");
        if (body.Length == 0) return Json(HttpStatusCode.BadRequest, "{\"error\":\"empty body\"}");
        Files[pathname] = body;
        return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            url = $"https://{PublicHost}/{pathname}",
            downloadUrl = $"https://{PublicHost}/{pathname}?download=1",
            pathname,
            contentType,
            size = body.Length
        }));
    }

    private HttpResponseMessage List(Uri uri)
    {
        if (FailList) return Json(HttpStatusCode.InternalServerError, "{\"error\":\"listing unavailable\"}");
        var query = ParseQuery(uri.Query);
        var prefix = query.GetValueOrDefault("prefix", string.Empty);
        var limit = int.TryParse(query.GetValueOrDefault("limit"), out var asked) ? asked : 1000;
        if (PageLimitOverride > 0) limit = Math.Min(limit, PageLimitOverride);
        var offset = int.TryParse(query.GetValueOrDefault("cursor"), out var cursor) ? cursor : 0;
        var matching = Files.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(key => key, StringComparer.Ordinal).ToList();
        var page = matching.Skip(offset).Take(limit).ToList();
        var next = offset + page.Count;
        var hasMore = next < matching.Count;
        return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new
        {
            blobs = page.Select(key => new { url = $"https://{PublicHost}/{key}", pathname = key, size = Files[key].Length }).ToArray(),
            hasMore,
            cursor = hasMore ? next.ToString() : null
        }));
    }

    private HttpResponseMessage Delete(byte[] body)
    {
        using var document = JsonDocument.Parse(body);
        var urls = document.RootElement.GetProperty("urls").EnumerateArray()
            .Select(element => element.GetString() ?? string.Empty).ToList();
        foreach (var url in urls) Files.Remove(new Uri(url).AbsolutePath.TrimStart('/'));
        return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new { deleted = urls.Count }));
    }

    private HttpResponseMessage Public(HttpRequestMessage request, Uri uri)
    {
        var pathname = uri.AbsolutePath.TrimStart('/');
        if (!Files.TryGetValue(pathname, out var content)) return new HttpResponseMessage(HttpStatusCode.NotFound);
        // HEAD asks for the length only; the range cases below are what a playing audio element triggers.
        if (request.Method == HttpMethod.Head)
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ProbeContent(content, this) };
        var asked = request.Headers.Range?.Ranges.FirstOrDefault();
        if (RangeMode != PublicRangeMode.Full && asked?.From is long from)
        {
            var to = asked.To is long end ? (int)Math.Min(end, content.Length - 1) : content.Length - 1;
            var slice = content[(int)from..(to + 1)];
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ProbeContent(slice, this) };
            // PartialWithoutHeader models a proxy that answered 206 but dropped the range metadata.
            if (RangeMode == PublicRangeMode.PartialWithHeader)
                response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, content.Length);
            return response;
        }
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ProbeContent(content, this) };
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            result[Uri.UnescapeDataString(parts[0])] = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
        }
        return result;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public void NoteBody(ProbeContent body) => LastBody = body;
    public void NoteDisposed() => DisposedBodies++;
}

enum PublicRangeMode { Full, PartialWithHeader, PartialWithoutHeader }

/// <summary>A response body that remembers whether it was disposed, to prove the range code closes it.</summary>
sealed class ProbeContent : ByteArrayContent
{
    private readonly StubBlobApi owner;

    public ProbeContent(byte[] bytes, StubBlobApi owner) : base(bytes)
    {
        this.owner = owner;
        owner.NoteBody(this);
    }

    public bool Disposed { get; private set; }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !Disposed)
        {
            Disposed = true;
            owner.NoteDisposed();
        }
        base.Dispose(disposing);
    }
}
