using System.Text.Json;
using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Services;

/// <summary>
/// Puts photos that are already in the store into gallery albums, for pictures uploaded outside the admin or
/// carried over from an older host: the files exist but no album lists them, so no page ever shows them. A file
/// that any album already lists is skipped, so running the same manifest twice adds nothing.
/// </summary>
public static class GalleryImport
{
    public sealed class Manifest
    {
        public List<Album> Albums { get; set; } = [];
    }

    public sealed class Album
    {
        public string Title { get; set; } = "";
        public DateTime Date { get; set; } = DateTime.Today;
        public string? Description { get; set; }
        public bool Published { get; set; } = true;
        /// <summary>Optional fixed address for the album page; a new album gets one from its title and date.</summary>
        public string? Slug { get; set; }
        /// <summary>Store paths such as gallery/name.webp, in the order the album should show them.</summary>
        public List<string> Files { get; set; } = [];
    }

    /// <summary>
    /// The manifest is the record of the church's own words, so it owns the album's title, date, description,
    /// visibility and address. Adopting replaces those on an existing album when they differ, and adds the
    /// listed photos. Photos are never removed: an album keeps a picture the manifest does not list.
    /// </summary>
    public static async Task AdoptAsync(MediaDbContext db, IMediaStorage storage, string manifestPath, CancellationToken token = default)
    {
        await using var input = File.OpenRead(manifestPath);
        var manifest = await JsonSerializer.DeserializeAsync<Manifest>(input,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, token)
            ?? throw new InvalidOperationException("The gallery manifest is empty.");
        if (manifest.Albums.Count == 0) throw new InvalidOperationException("The gallery manifest lists no albums.");

        // Every file name already used by a photo, in any album: this is what makes a second run a no-op.
        var used = (await db.GalleryPhotos.AsNoTracking().Select(x => x.File).ToListAsync(token))
            .Select(name => Path.GetFileName(name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var spec in manifest.Albums)
        {
            var title = spec.Title.Trim();
            if (title.Length == 0) throw new InvalidOperationException("An album in the manifest has no title.");

            var album = await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Title == title, token);
            var created = album is null;
            if (album is null)
            {
                album = new GalleryAlbum
                {
                    Title = title,
                    Description = string.IsNullOrWhiteSpace(spec.Description) ? null : spec.Description.Trim(),
                    Date = GalleryDate(spec.Date),
                    Published = spec.Published
                };
                album.Slug = string.IsNullOrWhiteSpace(spec.Slug)
                    ? GallerySlug.Create(album.Title, album.Date, album.Id)
                    : spec.Slug.Trim();
                db.GalleryAlbums.Add(album);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(spec.Description) &&
                    !string.Equals(album.Description, spec.Description.Trim(), StringComparison.Ordinal))
                {
                    // A manifest is the record of the church's own words, so a stale or placeholder description on
                    // the album is replaced with the one it lists. An empty manifest description leaves the album alone.
                    album.Description = spec.Description.Trim();
                    Console.WriteLine($"{title}: description updated.");
                }
                var date = GalleryDate(spec.Date);
                if (album.Date != date)
                {
                    Console.WriteLine($"{title}: date {album.Date:yyyy-MM-dd} -> {date:yyyy-MM-dd}.");
                    album.Date = date;
                }
                if (album.Published != spec.Published)
                {
                    Console.WriteLine($"{title}: published {album.Published} -> {spec.Published}.");
                    album.Published = spec.Published;
                }
                // The slug is fixed when an album is created, so a corrected one needs the old address kept by a
                // redirect; see the retired slugs in Program.cs.
                if (!string.IsNullOrWhiteSpace(spec.Slug) &&
                    !string.Equals(album.Slug, spec.Slug.Trim(), StringComparison.Ordinal))
                {
                    Console.WriteLine($"{title}: address /Gallery/Album/{album.Slug} -> /Gallery/Album/{spec.Slug.Trim()}. Add a redirect for the old one.");
                    album.Slug = spec.Slug.Trim();
                }
            }

            var sortOrder = album.Photos.Count == 0 ? 0 : album.Photos.Max(x => x.SortOrder) + 1;
            var added = 0;
            var missing = new List<string>();
            foreach (var file in spec.Files)
            {
                var name = Path.GetFileName(file.Replace('\\', '/').Trim());
                if (name.Length == 0 || used.Contains(name)) continue;
                if (!await storage.ExistsAsync(MediaKeys.Gallery + name, token)) { missing.Add(name); continue; }
                album.Photos.Add(new GalleryPhoto
                {
                    AlbumId = album.Id,
                    File = name,
                    Caption = "",
                    AltText = "",
                    Seed = false,
                    SortOrder = sortOrder++
                });
                used.Add(name);
                added++;
            }

            if (string.IsNullOrWhiteSpace(album.CoverPhotoId) && album.Photos.Count > 0) album.CoverPhotoId = album.Photos[0].Id;
            await db.SaveChangesAsync(token);
            Console.WriteLine($"{title}: {(created ? "created" : "already existed")}, {added} photo(s) added, {album.Photos.Count} in the album, published={album.Published}.");
            if (missing.Count > 0) Console.WriteLine($"  not in the store, skipped: {string.Join(", ", missing)}");
        }
    }

    /// <summary>
    /// Writes the albums in the database back out as a manifest, so an edit made in Admin can become the record
    /// that a restore or another machine uses. Titles, dates, descriptions, visibility, addresses and file order
    /// all come from the database.
    /// </summary>
    public static async Task ExportAsync(MediaDbContext db, string path, CancellationToken token = default)
    {
        if (File.Exists(path)) throw new InvalidOperationException($"{path} already exists. Choose a new file name, so no manifest is overwritten.");
        var albums = await db.GalleryAlbums.AsNoTracking()
            .Include(x => x.Photos)
            .OrderBy(x => x.Date).ThenBy(x => x.Title)
            .ToListAsync(token);
        var manifest = new Manifest
        {
            Albums = albums.Select(album => new Album
            {
                Title = album.Title,
                // The album date is stored as UTC one hour before local midnight; put the church's own day back.
                Date = DateTime.SpecifyKind(album.Date, DateTimeKind.Utc).AddHours(1).Date,
                Description = album.Description,
                Published = album.Published,
                Slug = album.Slug,
                Files = album.Photos.OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                    .Select(x => MediaKeys.Gallery + Path.GetFileName(x.File)).ToList()
            }).ToList()
        };
        await using var output = File.Create(path);
        await JsonSerializer.SerializeAsync(output, manifest,
            new JsonSerializerOptions { WriteIndented = true }, token);
        Console.WriteLine($"Wrote {manifest.Albums.Count} album(s) to {path}.");
    }

    /// <summary>The upload form keeps the chosen day as UTC midnight minus the hour the service starts; match it.</summary>
    private static DateTime GalleryDate(DateTime date) => DateTime.SpecifyKind(date.Date.AddHours(-1), DateTimeKind.Utc);
}
