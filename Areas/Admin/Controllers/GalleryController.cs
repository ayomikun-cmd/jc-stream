using CovenantMedia.Data;
using CovenantMedia.Models;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class GalleryController(MediaDbContext db, GalleryStore store, ImageOptimizer images) : Controller
{
    // Photos are uploaded one at a time by wwwroot/js/gallery-upload.js, which is what lets the page show a
    // progress bar and accept a whole event's photos. Upload stays as the no-JavaScript fallback.
    public const long MaxPhotoBytes = 25_000_000;
    public const int MaxPhotosPerAlbum = 100;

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

    /// <summary>No-JavaScript fallback: one request carrying up to ten photos.</summary>
    [HttpPost, RequestSizeLimit(85_000_000), RequestFormLimits(MultipartBodyLengthLimit = 85_000_000)]
    public async Task<IActionResult> Upload(string? albumId, string? title, DateTime date, string? description, List<IFormFile> photos)
    {
        var result = await SavePhotos(albumId, title, date, description, photos, 10);
        TempData["Notice"] = result.Error ?? (result.CreatedAlbum
            ? "Photos uploaded. This album is private until you publish it."
            : "Photos added to the album.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// One photo per request, used by the gallery page script. Each call answers with the album id so the
    /// next photo joins the album created by the first one.
    /// </summary>
    [HttpPost, RequestSizeLimit(30_000_000), RequestFormLimits(MultipartBodyLengthLimit = 30_000_000)]
    public async Task<IActionResult> UploadOne(string? albumId, string? title, DateTime date, string? description, IFormFile? photo)
    {
        var result = await SavePhotos(albumId, title, date, description,
            photo is null ? [] : [photo], 1);
        return Json(new { ok = result.Error is null, albumId = result.AlbumId, added = result.Added, error = result.Error });
    }

    private async Task<(string? AlbumId, string? Error, int Added, bool CreatedAlbum)> SavePhotos(
        string? albumId, string? title, DateTime date, string? description, List<IFormFile> photos, int perRequestLimit)
    {
        title = title?.Trim();
        description = description?.Trim();
        if (photos.Count == 0) return (albumId, "Choose at least one photo.", 0, false);
        if (photos.Count > perRequestLimit) return (albumId, perRequestLimit == 1
            ? "Upload one photo per request."
            : $"Choose 1–{perRequestLimit} photos at a time.", 0, false);
        if (string.IsNullOrWhiteSpace(albumId) && string.IsNullOrWhiteSpace(title)) return (albumId, "Give the new album a title.", 0, false);
        if (title?.Length > 120) return (albumId, "The album title must be 120 characters or fewer.", 0, false);
        if (date == default) return (albumId, "Choose the service or event date.", 0, false);
        if (description?.Length > 1000) return (albumId, "The album description must be 1,000 characters or fewer.", 0, false);

        var album = string.IsNullOrWhiteSpace(albumId) ? null : await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Id == albumId);
        if (!string.IsNullOrWhiteSpace(albumId) && album is null) return (albumId, "That album no longer exists. Reload the page and try again.", 0, false);
        if (album is not null && album.Photos.Count + photos.Count > MaxPhotosPerAlbum)
            return (album.Id, $"An album can contain up to {MaxPhotosPerAlbum} photos.", 0, false);

        var prepared = new List<(IFormFile File, string Extension, byte[] Bytes)>();
        foreach (var photo in photos)
        {
            if (photo.Length is < 12 or > MaxPhotoBytes)
                return (album?.Id, $"{photo.FileName} is {photo.Length / 1_000_000d:0.#} MB. Each photo must be under {MaxPhotoBytes / 1_000_000} MB.", 0, false);
            var header = new byte[12];
            await using var input = photo.OpenReadStream();
            await input.ReadExactlyAsync(header);
            string? extension = header[0] == 255 && header[1] == 216 && header[2] == 255 ? ".jpg" : header.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? ".png" : null;
            if (extension is null)
                return (album?.Id, $"{photo.FileName} is not a JPEG or PNG. Convert HEIC photos before uploading.", 0, false);
            // Downscale and re-encode once, on the way in, so neither the gallery page nor a phone pays for
            // the camera's original size. A file the encoder cannot read is stored as it arrived.
            byte[] bytes;
            using (var buffer = new MemoryStream())
            {
                await using var source = photo.OpenReadStream();
                await source.CopyToAsync(buffer);
                bytes = buffer.ToArray();
            }
            var webp = images.ToWebp(new MemoryStream(bytes), 1920);
            prepared.Add((photo, webp is null ? extension : ".webp", webp ?? bytes));
        }

        var newAlbum = album is null;
        album ??= new GalleryAlbum { Title = title!, Description = description, Date = DateTime.SpecifyKind(date.Date.AddHours(-1), DateTimeKind.Utc), Published = false };
        if (newAlbum) album.Slug = GallerySlug.Create(title!, date.Date, album.Id);
        if (!newAlbum && !string.IsNullOrWhiteSpace(description)) album.Description = description;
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
                await System.IO.File.WriteAllBytesAsync(store.PhotoPath(photo), item.Bytes);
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
        return (album.Id, null, addedPhotos.Count, newAlbum);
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

    /// <summary>Re-encodes photos uploaded before WebP, shrinking what visitors download without touching captions.</summary>
    [HttpPost]
    public async Task<IActionResult> OptimizeExisting()
    {
        var photos = await db.GalleryPhotos.Where(photo => !photo.Seed).ToListAsync();
        var optimised = 0;
        long saved = 0;
        foreach (var photo in photos)
        {
            var current = store.PhotoPath(photo);
            if (!System.IO.File.Exists(current) || Path.GetExtension(current).Equals(".webp", StringComparison.OrdinalIgnoreCase)) continue;
            byte[] original;
            try { original = await System.IO.File.ReadAllBytesAsync(current); } catch (IOException) { continue; }
            var webp = images.ToWebp(new MemoryStream(original), 1920);
            if (webp is null || webp.Length >= original.Length) continue;
            var newName = Path.GetFileNameWithoutExtension(photo.File) + ".webp";
            var target = Path.Combine(store.DirectoryPath, newName);
            await System.IO.File.WriteAllBytesAsync(target, webp);
            photo.File = newName;
            if (!string.Equals(current, target, StringComparison.OrdinalIgnoreCase)) System.IO.File.Delete(current);
            saved += original.Length - webp.Length;
            optimised++;
        }
        if (optimised > 0) await db.SaveChangesAsync();
        TempData["Notice"] = optimised == 0
            ? "Every gallery photo is already in the smaller WebP format."
            : $"Optimised {optimised} photo(s), saving {saved / 1_000_000d:0.0} MB of downloads.";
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
