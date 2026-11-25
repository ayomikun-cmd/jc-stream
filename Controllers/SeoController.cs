using System.Text;
using System.Xml.Linq;
using CovenantMedia.Data;
using CovenantMedia.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Controllers;

/// <summary>
/// The sitemap and robots file are generated rather than hand-written so every published message and
/// gallery album is discoverable, and so the address follows the domain the request arrived on.
/// </summary>
public sealed class SeoController(MediaDbContext db, IConfiguration configuration) : Controller
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    [HttpGet("/sitemap.xml")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Sitemap()
    {
        var origin = SiteOrigin.Resolve(Request, configuration);
        var urls = new List<XElement>();
        void Add(string path, DateTime? lastModified = null, string? priority = null)
        {
            var element = new XElement(Ns + "url", new XElement(Ns + "loc", origin + path));
            if (lastModified.HasValue)
                element.Add(new XElement(Ns + "lastmod", lastModified.Value.ToString("yyyy-MM-dd")));
            if (priority is not null) element.Add(new XElement(Ns + "priority", priority));
            urls.Add(element);
        }

        Add("/", null, "1.0");
        Add("/Live/Watch", null, "0.9");
        Add("/Live/Listen");
        Add("/Services", null, "0.9");
        Add("/Services/Series", null, "0.6");
        Add("/Home/About");
        Add("/Home/Ministries");
        Add("/Home/Events");
        Add("/Home/Give");
        Add("/Home/FAQ");
        Add("/Connect/NewHere");
        Add("/Connect/Prayer");
        Add("/Gallery");
        Add("/Testimonies");
        Add("/podcast.xml");

        var services = await db.Services.AsNoTracking()
            .Where(x => x.IsPublished && !x.IsLive)
            .Select(x => new { x.Id, x.StartsAtUtc })
            .ToListAsync();
        foreach (var service in services)
            Add($"/Services/Details/{service.Id}", service.StartsAtUtc, "0.7");

        var series = await db.Series.AsNoTracking()
            .Where(x => x.Services.Any(s => s.IsPublished && !s.IsLive))
            .Select(x => new { x.Id })
            .ToListAsync();
        foreach (var item in series)
            Add($"/Services/Series/{item.Id}", null, "0.5");

        var albums = await db.GalleryAlbums.AsNoTracking()
            .Where(x => x.Published && x.Photos.Any())
            .Select(x => new { x.Slug, x.Date })
            .ToListAsync();
        foreach (var album in albums)
            Add($"/Gallery/Album/{album.Slug}", album.Date, "0.6");

        var document = new XDocument(new XDeclaration("1.0", "utf-8", null),
            new XElement(Ns + "urlset", urls));
        return Content(document.Declaration + Environment.NewLine + document, "application/xml; charset=utf-8");
    }

    [HttpGet("/robots.txt")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public IActionResult Robots()
    {
        var origin = SiteOrigin.Resolve(Request, configuration);
        var text = new StringBuilder()
            .AppendLine("User-agent: *")
            .AppendLine("Allow: /")
            .AppendLine("Disallow: /Admin")
            .AppendLine("Disallow: /Admin/Account/Login")
            .AppendLine("Disallow: /api/")
            .AppendLine("Disallow: /Connect/Thanks")
            .AppendLine("Disallow: /Testimonies/Thanks")
            .AppendLine()
            .AppendLine($"Sitemap: {origin}/sitemap.xml")
            .ToString();
        return Content(text, "text/plain; charset=utf-8");
    }
}
