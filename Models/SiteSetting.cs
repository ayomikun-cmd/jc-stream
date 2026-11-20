using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

/// <summary>
/// Settings the church changes from the admin without a redeploy. There is exactly one row (Id = 1) so the
/// admin page edits values instead of creating records. The church-wide audio stream lives here because a
/// free Icecast/HLS mount is a single URL for the whole church, not something to retype on every service.
/// </summary>
public sealed class SiteSetting
{
    public int Id { get; set; } = 1;

    /// <summary>
    /// Public HTTPS audio stream (Icecast MP3/AAC or an .m3u8 audio rendition). A service's own LiveAudioUrl
    /// wins over this; when neither is set the live page says so instead of rendering an empty player.
    /// </summary>
    [HttpsUrl, StringLength(2048)]
    public string? ChurchLiveAudioUrl { get; set; }
}
