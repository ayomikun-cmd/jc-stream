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
        /// <summary>Store paths such as gallery/name.webp, in the order the album should show them.</summary>
        public List<string> Files { get; set; } = [];
    }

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
                album.Slug = GallerySlug.Create(album.Title, album.Date, album.Id);
                db.GalleryAlbums.Add(album);
            }
            else if (!string.IsNullOrWhiteSpace(spec.Description) &&
                     !string.Equals(album.Description, spec.Description.Trim(), StringComparison.Ordinal))
            {
                // A manifest is the record of the church's own words, so a stale or placeholder description on
                // the album is replaced with the one it lists. An empty manifest description leaves the album alone.
                album.Description = spec.Description.Trim();
                Console.WriteLine($"{title}: description updated.");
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

    /// <summary>The upload form keeps the chosen day as UTC midnight minus the hour the service starts; match it.</summary>
    private static DateTime GalleryDate(DateTime date) => DateTime.SpecifyKind(date.Date.AddHours(-1), DateTimeKind.Utc);
}
