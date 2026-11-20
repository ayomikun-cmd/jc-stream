using System.Text.RegularExpressions;
namespace CovenantMedia.Services;

// Sermon audio uploaded from the admin service form. It lives in App_Data/recordings rather than wwwroot
// because a deploy replaces wwwroot, and losing every uploaded sermon on the next upload would be worse than
// serving the bytes through the app. Files are served by the /recordings/{file} endpoint in Program.cs.
public sealed class RecordingAudioStore(IWebHostEnvironment environment)
{
 public const long MaxBytes = 100L * 1024 * 1024;
 // Room for the multipart wrapper around the file itself.
 public const long UploadLimitBytes = MaxBytes + 4L * 1024 * 1024;
 public const string UrlPrefix = "/recordings/";
 // Names are generated here, so a URL may only ever be one flat file name: no folders, no traversal.
 private static readonly Regex ManagedUrl = new(@"^/recordings/(?<name>[A-Za-z0-9_-]{1,80}\.mp3)$", RegexOptions.Compiled);
 private const string PartSuffix = ".part";
 private string Folder => Path.Combine(environment.ContentRootPath, "App_Data", "recordings");

 public bool IsSupported(IFormFile file) =>
  file.Length > 0 && Path.GetExtension(file.FileName).Equals(".mp3", StringComparison.OrdinalIgnoreCase);

 // True only for a URL this store produced, so replacing a service's audio never deletes an external file.
 public bool IsManaged(string? url) => url is not null && ManagedUrl.IsMatch(url);

 public string? PathFor(string? url)
 {
  var match = url is null ? Match.Empty : ManagedUrl.Match(url);
  return match.Success ? Path.Combine(Folder, match.Groups["name"].Value) : null;
 }

 // The upload is written to a .part file and only gets its playable name once every byte is on disk, so an
 // interrupted upload can never leave a truncated MP3 that a visitor could open.
 public async Task<string> SaveAsync(IFormFile file, string? title, CancellationToken token)
 {
  Directory.CreateDirectory(Folder);
  DeleteAbandonedUploads();
  // The random suffix keeps two services with the same title from overwriting each other.
  var name = Slug(title) + "-" + Guid.NewGuid().ToString("N")[..8] + ".mp3";
  var finalPath = Path.Combine(Folder, name);
  var partPath = finalPath + PartSuffix;
  try
  {
   await using (var write = File.Create(partPath))
   await using (var read = file.OpenReadStream())
    await read.CopyToAsync(write, token);
   File.Move(partPath, finalPath);
  }
  catch
  {
   TryDelete(partPath);
   throw;
  }
  return UrlPrefix + name;
 }

 public void Delete(string? url) => TryDelete(PathFor(url));

 // A .part left by a request whose connection died is finished or removed with the request; anything still
 // lying around hours later belongs to a killed process.
 private void DeleteAbandonedUploads()
 {
  try
  {
   foreach (var partPath in Directory.EnumerateFiles(Folder, "*" + PartSuffix))
    if (DateTime.UtcNow - File.GetLastWriteTimeUtc(partPath) > TimeSpan.FromHours(1)) TryDelete(partPath);
  }
  catch (IOException) { }
 }

 private static void TryDelete(string? path)
 {
  try { if (path is not null && File.Exists(path)) File.Delete(path); }
  catch (IOException) { /* A file still open by a visitor's player: leave it, it is unreferenced anyway. */ }
  catch (UnauthorizedAccessException) { }
 }

 private static string Slug(string? text)
 {
  var cleaned = Regex.Replace((text ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
  if (cleaned.Length > 60) cleaned = cleaned[..60].Trim('-');
  return cleaned.Length == 0 ? "service" : cleaned;
 }
}
