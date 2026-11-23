using System.ComponentModel.DataAnnotations;
namespace CovenantMedia.Models;

public sealed class RecordingVideoUrlAttribute : ValidationAttribute
{
 public RecordingVideoUrlAttribute() : base("Use a YouTube or Facebook link, or a direct HTTPS MP4/HLS video URL.") { }
 public override bool IsValid(object? value)
 {
  if (value is null || string.IsNullOrWhiteSpace(value.ToString())) return true;
  if (!Uri.TryCreate(value.ToString(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo)) return false;
  var host = uri.Host.ToLowerInvariant();
  var supportedVideoSite = host == "youtu.be" || host == "youtube.com" || host.EndsWith(".youtube.com") || host == "youtube-nocookie.com" || host.EndsWith(".youtube-nocookie.com") || host == "facebook.com" || host.EndsWith(".facebook.com") || host == "fb.watch" || host.EndsWith(".fb.watch");
  var extension = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
  return supportedVideoSite || extension is ".mp4" or ".m3u8" or ".webm";
 }
}

public sealed class FacebookVideoUrlAttribute : ValidationAttribute
{
 public FacebookVideoUrlAttribute() : base("Use a public Facebook video link (facebook.com or fb.watch).") { }
 public override bool IsValid(object? value) => value is null || string.IsNullOrWhiteSpace(value.ToString()) || RecordingLinks.IsFacebook(value.ToString());
}

public sealed class YouTubeVideoUrlAttribute : ValidationAttribute
{
 public YouTubeVideoUrlAttribute() : base("Use a public YouTube video link (youtube.com or youtu.be).") { }
 public override bool IsValid(object? value) => value is null || string.IsNullOrWhiteSpace(value.ToString()) || RecordingLinks.YouTubeEmbedUrl(value.ToString()) is not null;
}

public sealed class ThumbnailReferenceAttribute : ValidationAttribute
{
 public ThumbnailReferenceAttribute() : base("Use an existing /images/ file or a secure HTTPS image URL.") { }
 public override bool IsValid(object? value)
 {
  if (value is null || string.IsNullOrWhiteSpace(value.ToString())) return true;
  var text = value.ToString()!;
  if (text.StartsWith("/images/", StringComparison.Ordinal))
   return !text.Contains("..", StringComparison.Ordinal) && Uri.TryCreate("https://local.invalid" + text, UriKind.Absolute, out var local) && new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(Path.GetExtension(local.AbsolutePath).ToLowerInvariant());
  return Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo);
 }
}

public class Service
{
 public int Id { get; set; }
 [Required, StringLength(160)] public string Title { get; set; } = "";
 [StringLength(4000)] public string? Description { get; set; }
 [StringLength(200)] public string? Scripture { get; set; }
 public DateTime StartsAtUtc { get; set; } = DateTime.UtcNow;
 public int? SpeakerId { get; set; }
 public Speaker? Speaker { get; set; }
 public int? SeriesId { get; set; }
 public Series? Series { get; set; }
 public bool AudioOnly { get; set; }
 [StringLength(12000)] public string? MessageDraft { get; set; }
 [StringLength(100000)] public string? Transcript { get; set; }
 public bool IsPublished { get; set; }
 public bool IsLive { get; set; }
 [HttpsUrl, StringLength(2048)] public string? FacebookLiveUrl { get; set; }
 [HttpsUrl, StringLength(2048)] public string? YouTubeLiveUrl { get; set; }
 [HttpsUrl, StringLength(2048)] public string? LiveAudioUrl { get; set; }
 [RecordingVideoUrl, StringLength(2048)] public string? VideoRecordingUrl { get; set; }
 // Per-platform recording links. When both are filled the message page shows a YouTube/Facebook switch,
 // exactly like the live page; VideoRecordingUrl stays for direct MP4/HLS files and older single links.
 [FacebookVideoUrl, StringLength(2048)] public string? FacebookRecordingUrl { get; set; }
 [YouTubeVideoUrl, StringLength(2048)] public string? YouTubeRecordingUrl { get; set; }
 [AudioRecordingUrl, StringLength(2048)] public string? AudioRecordingUrl { get; set; }
 [ThumbnailReference, StringLength(2048)] public string? ThumbnailUrl { get; set; }
 public bool HasRecording => !string.IsNullOrWhiteSpace(VideoRecordingUrl) || !string.IsNullOrWhiteSpace(FacebookRecordingUrl) || !string.IsNullOrWhiteSpace(YouTubeRecordingUrl);
 // Filled by the admin "Add replay" panel after it tests the recording link, so a video that is deleted
 // or made private upstream shows up as broken instead of silently showing an empty player.
 public DateTime? RecordingCheckedAtUtc { get; set; }
 [StringLength(16)] public string? RecordingCheckStatus { get; set; }
 [StringLength(300)] public string? RecordingCheckNote { get; set; }
 [Timestamp] public byte[] RowVersion { get; set; } = [];
}
public class Speaker
{
 public int Id { get; set; }
 [Required, StringLength(120)] public string Name { get; set; } = "";
 [StringLength(2000)] public string? Biography { get; set; }
 public ICollection<Service> Services { get; set; } = [];
}
public class Series
{
 public int Id { get; set; }
 [Required, StringLength(160)] public string Title { get; set; } = "";
 [StringLength(2000)] public string? Description { get; set; }
 public ICollection<Service> Services { get; set; } = [];
}
// The audio field accepts an external HTTPS link or a file this site stores itself (/recordings/...), which is
// what the upload control on the service editor fills in.
public sealed class AudioRecordingUrlAttribute : ValidationAttribute
{
 public AudioRecordingUrlAttribute() : base("Use an HTTPS audio URL, or upload an MP3 with the control below.") { }
 public override bool IsValid(object? value)
 {
  if (value is null || string.IsNullOrWhiteSpace(value.ToString())) return true;
  var text = value.ToString()!.Trim();
  if (text.StartsWith(CovenantMedia.Services.RecordingAudioStore.UrlPrefix, StringComparison.Ordinal))
   return !text.Contains("..", StringComparison.Ordinal) && Path.GetExtension(text).Equals(".mp3", StringComparison.OrdinalIgnoreCase);
  return new HttpsUrlAttribute().IsValid(text);
 }
}

public sealed class HttpsUrlAttribute : ValidationAttribute
{
 public HttpsUrlAttribute() : base("Enter a full HTTPS URL, or leave blank.") {}
 public override bool IsValid(object? value) => value is null || string.IsNullOrWhiteSpace(value.ToString()) ||
 (Uri.TryCreate(value.ToString(), UriKind.Absolute, out var uri) && uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo));
}

