using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

/// <summary>
/// A photo pulled from the church's Facebook or Instagram page. It lives here, not in the gallery, until a
/// member of the media team approves it; approving copies the file into the gallery and creates a GalleryPhoto.
/// Rejected rows are kept so the same post is not downloaded and offered again on every check.
/// </summary>
public sealed class SocialImportPhoto
{
    [StringLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [Required, StringLength(16)] public string Source { get; set; } = SocialImportSource.Facebook;
    [Required, StringLength(120)] public string ExternalId { get; set; } = "";
    [StringLength(500)] public string? Permalink { get; set; }
    [StringLength(1000)] public string? Caption { get; set; }
    [Required, StringLength(120)] public string File { get; set; } = "";
    public DateTime PostedUtc { get; set; }
    public DateTime DiscoveredUtc { get; set; } = DateTime.UtcNow;
    [Required, StringLength(16)] public string Status { get; set; } = SocialImportStatus.Pending;
    public DateTime? ReviewedUtc { get; set; }
    [StringLength(32)] public string? AlbumId { get; set; }
    [StringLength(32)] public string? PhotoId { get; set; }
}

public static class SocialImportSource
{
    public const string Facebook = "facebook";
    public const string Instagram = "instagram";

    public static string Label(string source) =>
        source == Instagram ? "Instagram" : "Facebook";
}

public static class SocialImportStatus
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
}
