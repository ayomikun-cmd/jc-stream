namespace CovenantMedia.Infrastructure;

/// <summary>
/// The public address of the site, used for canonical links, the sitemap and the podcast feed.
/// Set Site__PublicUrl on the host when the church moves to its own domain; until then the request's own
/// scheme and host are correct.
/// </summary>
public static class SiteOrigin
{
    public static string Resolve(HttpRequest request, IConfiguration configuration)
    {
        var configured = configuration["Site:PublicUrl"];
        if (!string.IsNullOrWhiteSpace(configured) &&
            Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps)
            return $"{uri.Scheme}://{uri.Authority}";
        return $"{request.Scheme}://{request.Host}";
    }

    /// <summary>Turns a site-relative path into an absolute URL; an external URL is returned unchanged.</summary>
    public static string Absolute(string origin, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return origin + "/";
        if (Uri.TryCreate(path, UriKind.Absolute, out var absolute)) return absolute.ToString();
        return origin + (path.StartsWith('/') ? path : "/" + path);
    }
}
