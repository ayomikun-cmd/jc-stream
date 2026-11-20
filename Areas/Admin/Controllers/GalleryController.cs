using CovenantMedia.Data;
using CovenantMedia.Models;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class GalleryController(MediaDbContext db, GalleryStore store) : Controller
{
    public async Task<IActionResult> Index() => View(await db.GalleryAlbums.AsNoTracking().Include(x => x.Photos).OrderByDescending(x => x.Date).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> EditPhoto(string id)
    {
        var photo = await db.GalleryPhotos.Include(x => x.Album).SingleOrDefaultAsync(x => x.Id == id);
        return photo is null ? NotFound() : View("EditPhoto", new GalleryPhotoDescriptionInput { Id = photo.Id, Caption = photo.Caption, AltText = photo.AltText });
    }

    [HttpPost]
    public async Task<IActionResult> SavePhoto(GalleryPhotoDescriptionInput input)
    {
        var caption = input.Caption?.Trim() ?? "";
        var altText = input.AltText?.Trim() ?? "";
        input.Caption = caption;
        input.AltText = altText;
        var photo = await db.GalleryPhotos.Include(x => x.Album).SingleOrDefaultAsync(x => x.Id == input.Id);
        if (photo is null) return NotFound();
        if (!ModelState.IsValid) return View("EditPhoto", input);
        photo.Caption = caption;
        photo.AltText = altText;
        await db.SaveChangesAsync();
        TempData["Notice"] = "Photo description saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> SaveAlbum(string id, string? description)
    {
        var album = await db.GalleryAlbums.FindAsync(id);
        if (album is null) return NotFound();
        description = description?.Trim();
        if (description?.Length > 1000)
        {
            TempData["Notice"] = "The album description must be 1,000 characters or fewer.";
            return RedirectToAction(nameof(Index));
        }
        album.Description = string.IsNullOrWhiteSpace(description) ? null : description;
        await db.SaveChangesAsync();
        TempData["Notice"] = "Album description saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Merge(string sourceId, string targetId)
    {
        if (sourceId == targetId) return BadRequest();
        var source = await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Id == sourceId);
        var target = await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Id == targetId);
        if (source is null || target is null) return NotFound();
        foreach (var photo in source.Photos)
        {
            photo.AlbumId = target.Id;
            target.Photos.Add(photo);
        }
        db.GalleryAlbums.Remove(source);
        await db.SaveChangesAsync();
        TempData["Notice"] = $"Photos merged into {target.Title}; the extra album was removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, RequestSizeLimit(85_000_000), RequestFormLimits(MultipartBodyLengthLimit = 85_000_000)]
    public async Task<IActionResult> Upload(string? albumId, string title, DateTime date, string? description, List<IFormFile> photos)
    {
        title = title?.Trim() ?? "";
        description = description?.Trim();
        if ((string.IsNullOrWhiteSpace(albumId) && string.IsNullOrWhiteSpace(title)) || title.Length > 120 || date == default || photos.Count is < 1 or > 10 || description?.Length > 1000)
        {
            TempData["Notice"] = "Choose 1–10 JPEG or PNG photos, each under 8 MB.";
            return RedirectToAction(nameof(Index));
        }

        var album = string.IsNullOrWhiteSpace(albumId) ? null : await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Id == albumId);
        if (!string.IsNullOrWhiteSpace(albumId) && album is null) return NotFound();

        var prepared = new List<(IFormFile File, string Extension)>();
        foreach (var photo in photos)
        {
            if (photo.Length is < 12 or > 8_000_000) { TempData["Notice"] = "Each photo must be under 8 MB."; return RedirectToAction(nameof(Index)); }
            var header = new byte[12];
            await using var input = photo.OpenReadStream();
            await input.ReadExactlyAsync(header);
            string? extension = header[0] == 255 && header[1] == 216 && header[2] == 255 ? ".jpg" : header.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? ".png" : null;
            if (extension is null) { TempData["Notice"] = "Only JPEG and PNG photos are supported. Convert HEIC photos before uploading."; return RedirectToAction(nameof(Index)); }
            prepared.Add((photo, extension));
        }

        var newAlbum = album is null;
        album ??= new GalleryAlbum { Title = title, Description = description, Date = DateTime.SpecifyKind(date.Date.AddHours(-1), DateTimeKind.Utc), Published = false };
        if (newAlbum) album.Slug = GallerySlug.Create(title, date.Date, album.Id);
        if (!newAlbum && !string.IsNullOrWhiteSpace(description)) album.Description = description;
        if (!newAlbum && album.Photos.Count + photos.Count > 100) { TempData["Notice"] = "An album can contain up to 100 photos."; return RedirectToAction(nameof(Index)); }
        var firstSortOrder = album.Photos.Count == 0 ? 0 : album.Photos.Max(photo => photo.SortOrder) + 1;
        var addedPhotos = new List<GalleryPhoto>();
        Directory.CreateDirectory(store.DirectoryPath);
        try
        {
            for (var i = 0; i < prepared.Count; i++)
            {
                var item = prepared[i];
                var photo = new GalleryPhoto { AlbumId = album.Id, File = Guid.NewGuid().ToString("N") + item.Extension, Caption = "", AltText = "", SortOrder = firstSortOrder + i };
                addedPhotos.Add(photo);
                await using var output = System.IO.File.Create(store.PhotoPath(photo));
                await item.File.CopyToAsync(output);
            }
            album.Photos.AddRange(addedPhotos);
            if (string.IsNullOrWhiteSpace(album.CoverPhotoId)) album.CoverPhotoId = addedPhotos[0].Id;
            if (newAlbum) db.GalleryAlbums.Add(album);
            await db.SaveChangesAsync();
        }
        catch
        {
            foreach (var photo in addedPhotos) if (System.IO.File.Exists(store.PhotoPath(photo))) System.IO.File.Delete(store.PhotoPath(photo));
            throw;
        }
        TempData["Notice"] = newAlbum ? "Photos uploaded. This album is private until you publish it." : "Photos added to the album.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Brings back photos whose files are still in the gallery folder but whose database entries were lost
    /// (for example after restoring a backup, moving the site, or replacing App_Data). Files are never moved.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> RecoverFromDisk()
    {
        Directory.CreateDirectory(store.DirectoryPath);
        var referenced = (await db.GalleryPhotos.AsNoTracking().Where(p => !p.Seed).Select(p => p.File).ToListAsync())
            .Select(name => Path.GetFileName(name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = Directory.EnumerateFiles(store.DirectoryPath)
            .Where(file => Path.GetExtension(file).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png")
            .Where(file => !referenced.Contains(Path.GetFileName(file)))
            .OrderBy(System.IO.File.GetLastWriteTimeUtc)
            .Take(100)
            .ToList();
        var stored = await db.GalleryPhotos.AsNoTracking().Where(p => !p.Seed).ToListAsync();
        var missing = stored.Count(photo => !System.IO.File.Exists(store.PhotoPath(photo)));
        if (files.Count == 0)
        {
            TempData["Notice"] = missing == 0
                ? "No unreferenced photos were found. Uploaded photos live in App_Data/Gallery on the server, so restore that folder from a backup if it was replaced."
                : $"No unreferenced files were found, and {missing} gallery entries have no file on disk. Restore App_Data/Gallery from a backup to bring them back.";
            return RedirectToAction(nameof(Index));
        }

        var album = new GalleryAlbum
        {
            Title = "Recovered photos",
            Description = "Photos found in the gallery folder and restored automatically.",
            Date = DateTime.SpecifyKind(DateTime.UtcNow.AddHours(-1), DateTimeKind.Utc),
            Published = true
        };
        album.Slug = GallerySlug.Create(album.Title, album.Date, album.Id);
        var sortOrder = 0;
        foreach (var file in files)
            album.Photos.Add(new GalleryPhoto { AlbumId = album.Id, File = Path.GetFileName(file), SortOrder = sortOrder++ });
        album.CoverPhotoId = album.Photos[0].Id;
        db.GalleryAlbums.Add(album);
        await db.SaveChangesAsync();
        TempData["Notice"] = $"Recovered {album.Photos.Count} photo(s) into a new published album, \"Recovered photos\"."
            + (missing > 0 ? $" {missing} other gallery entries still have no file on disk." : "");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Visibility(string id, bool published)
    {
        var album = await db.GalleryAlbums.FindAsync(id);
        if (album is null) return NotFound();
        album.Published = published;
        await db.SaveChangesAsync();
        TempData["Notice"] = published ? "Album published." : "Album made private.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> DeletePhoto(string id)
    {
        var photo = await db.GalleryPhotos.FindAsync(id);
        if (photo is null) return NotFound();
        var path = store.PhotoPath(photo);
        db.GalleryPhotos.Remove(photo);
        await db.SaveChangesAsync();
        if (!photo.Seed && System.IO.File.Exists(path)) System.IO.File.Delete(path);
        TempData["Notice"] = "Photo removed.";
        return RedirectToAction(nameof(Index));
    }
}
