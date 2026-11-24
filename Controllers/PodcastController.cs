using System.Xml.Linq;
using CovenantMedia.Data;
using CovenantMedia.Infrastructure;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Controllers;

/// <summary>
/// The sermon audio feed. One published service with an MP3 becomes one episode, so the archive can be
/// listed with Apple Podcasts, Spotify and every other podcast app without a second copy of the audio.
/// </summary>
public sealed class PodcastController(MediaDbContext db, IConfiguration configuration, RecordingAudioStore recordings) : Controller
{
    private static readonly XNamespace Itunes = "http://www.itunes.com/dtds/podcast-1.0.dtd";
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

    [HttpGet("/podcast.xml")]
    [ResponseCache(Duration = 600, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Feed()
    {
        var origin = SiteOrigin.Resolve(Request, configuration);
        var episodes = await db.Services.AsNoTracking().Include(x => x.Speaker).Include(x => x.Series)
            .Where(x => x.IsPublished && !x.IsLive && x.AudioRecordingUrl != null && x.AudioRecordingUrl != "")
            .OrderByDescending(x => x.StartsAtUtc).ThenByDescending(x => x.Id).Take(300).ToListAsync();

        var channel = new XElement("channel",
            new XElement("title", "RCCG Jesus Covenant — Sermon Audio"),
            new XElement("link", origin + "/Services"),
            new XElement("description", "Sermons and service messages from RCCG Jesus Covenant, The Hall of Miracles, Bodija, Ibadan. Listen to the Word wherever you are."),
            new XElement("language", "en-ng"),
            new XElement("copyright", $"© {DateTime.UtcNow.Year} RCCG Jesus Covenant"),
            new XElement("lastBuildDate", DateTime.UtcNow.ToString("r")),
            new XElement("generator", "RCCG Jesus Covenant Media"),
            new XElement("managingEditor", $"{ChurchContact.EmailPrimary} ({ChurchContact.Name})"),
            new XElement("webMaster", $"{ChurchContact.EmailPrimary} ({ChurchContact.Name})"),
            new XElement("image",
                new XElement("url", origin + "/images/podcast-cover.jpg"),
                new XElement("title", "RCCG Jesus Covenant — Sermon Audio"),
                new XElement("link", origin + "/Services")),
            new XElement(Itunes + "image", new XAttribute("href", origin + "/images/podcast-cover.jpg")),
            new XElement(Itunes + "author", ChurchContact.Name),
            new XElement(Itunes + "summary", "Sermons and service messages from RCCG Jesus Covenant, Bodija, Ibadan."),
            new XElement(Itunes + "explicit", "false"),
            new XElement(Itunes + "owner",
                new XElement(Itunes + "name", ChurchContact.Name),
                new XElement(Itunes + "email", ChurchContact.EmailPrimary)),
            new XElement(Itunes + "category", new XAttribute("text", "Religion & Spirituality"),
                new XElement(Itunes + "category", new XAttribute("text", "Christianity"))),
            new XElement(Atom + "link", new XAttribute("href", origin + "/podcast.xml"),
                new XAttribute("rel", "self"), new XAttribute("type", "application/rss+xml")));

        foreach (var episode in episodes)
        {
            var pageUrl = $"{origin}/Services/Details/{episode.Id}";
            var audioUrl = SiteOrigin.Absolute(origin, episode.AudioRecordingUrl);
            var byteLength = ManagedLength(episode.AudioRecordingUrl);
            var description = string.IsNullOrWhiteSpace(episode.Description)
                ? $"{(episode.Speaker?.Name ?? ChurchContact.Name)} preaches from {episode.Scripture ?? "the Word"}."
                : episode.Description!;
            var title = string.IsNullOrWhiteSpace(episode.Speaker?.Name)
                ? episode.Title
                : $"{episode.Title} — {episode.Speaker.Name}";

            channel.Add(new XElement("item",
                new XElement("title", title),
                new XElement("link", pageUrl),
                new XElement("guid", new XAttribute("isPermaLink", "false"), $"rccgjc-service-{episode.Id}"),
                new XElement("pubDate", DateTime.SpecifyKind(episode.StartsAtUtc, DateTimeKind.Utc).ToString("r")),
                new XElement("description", description),
                new XElement("enclosure", new XAttribute("url", audioUrl),
                    new XAttribute("length", byteLength), new XAttribute("type", "audio/mpeg")),
                new XElement(Itunes + "author", episode.Speaker?.Name ?? ChurchContact.Name),
                new XElement(Itunes + "subtitle", episode.Scripture ?? episode.Title),
                new XElement(Itunes + "summary", description),
                new XElement(Itunes + "explicit", "false"),
                new XElement(Itunes + "episodeType", "full")));
        }

        var document = new XDocument(new XDeclaration("1.0", "utf-8", null),
            new XElement("rss", new XAttribute("version", "2.0"),
                new XAttribute(XNamespace.Xmlns + "itunes", Itunes),
                new XAttribute(XNamespace.Xmlns + "atom", Atom),
                channel));

        return Content(document.Declaration + Environment.NewLine + document, "application/rss+xml; charset=utf-8");
    }

    /// <summary>The real byte size for a file this site stores; external audio cannot be measured here.</summary>
    private long ManagedLength(string? url)
    {
        var path = recordings.PathFor(url);
        try { return path is not null && System.IO.File.Exists(path) ? new FileInfo(path).Length : 0; }
        catch (IOException) { return 0; }
    }
}
