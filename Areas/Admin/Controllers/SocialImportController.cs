using CovenantMedia.Data;
using CovenantMedia.Models;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

/// <summary>
/// Photos collected from Facebook and Instagram wait here until the media team approves them. Approving copies
/// the photo into the gallery; rejecting deletes the download and remembers the post so it is not offered again.
/// </summary>
[Area("Admin"), Authorize]
public sealed class SocialImportController(MediaDbContext db, GalleryStore store, SocialImporter importer) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Albums = await db.GalleryAlbums.AsNoTracking().OrderByDescending(x => x.Date).ToListAsync();
        ViewBag.Setup = importer.Setup();
        ViewBag.LastRun = importer.LastRun;
        ViewBag.Reviewed = await db.SocialImportPhotos.AsNoTracking()
            .Where(x => x.Status != SocialImportStatus.Pending)
            .OrderByDescending(x => x.ReviewedUtc)
            .Take(12)
            .ToListAsync();
        return View(await db.SocialImportPhotos.AsNoTracking()
            .Where(x => x.Status == SocialImportStatus.Pending)
            .OrderByDescending(x => x.PostedUtc)
            .ToListAsync());
    }

    /// <summary>Serves a downloaded photo to the review page; the file is outside wwwroot on purpose.</summary>
    public async Task<IActionResult> Preview(string id)
    {
        var item = await db.SocialImportPhotos.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (item is null || item.Status != SocialImportStatus.Pending) return NotFound();
        var path = InboxFile(item);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        });
    }

    [HttpPost]
    public async Task<IActionResult> CheckNow()
    {
        var run = await importer.RunAsync(HttpContext.RequestAborted);
        TempData["Notice"] = run.Failed ? run.Note : run.Added > 0 ? $"Found {run.Added} new photo(s) for review." : run.Note;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Approve(string id, string? albumId, string? title, string? caption)
    {
        var item = await db.SocialImportPhotos.SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        if (item.Status != SocialImportStatus.Pending) return AlreadyReviewed();

        var (album, error, creating) = await ResolveAlbumAsync(albumId, title, item);
        if (album is null) return Notice(error!);

        var inbox = InboxFile(item);
        if (!System.IO.File.Exists(inbox))
            return Notice("That photo's downloaded file is missing. Reject it, then use Check for new photos now.");

        var stored = Attach(item, album, caption);
        try
        {
            await db.SaveChangesAsync();
        }
        catch
        {
            TryDelete(stored);
            throw;
        }
        TryDelete(inbox);
        TempData["Notice"] = creating
            ? $"Photo approved into the new album \"{album.Title}\". The album is private until you publish it."
            : $"Photo approved into \"{album.Title}\".";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Approves every photo still waiting, into one existing album or one new album.</summary>
    [HttpPost]
    public async Task<IActionResult> ApproveAll(string? albumId, string? title)
    {
        var pending = await db.SocialImportPhotos
            .Where(x => x.Status == SocialImportStatus.Pending)
            .OrderBy(x => x.PostedUtc)
            .ToListAsync();
        if (pending.Count == 0) return Notice("There are no photos waiting for review.");

        var (album, error, creating) = await ResolveAlbumAsync(albumId, title, pending[0]);
        if (album is null) return Notice(error!);

        var stored = new List<string>();
        var inboxes = new List<string>();
        var skipped = 0;
        foreach (var item in pending)
        {
            // The album can fill up while it is being filled, and a missing file is skipped rather than fatal.
            if (album.Photos.Count >= GalleryController.MaxPhotosPerAlbum) { skipped++; continue; }
            var inbox = InboxFile(item);
            if (!System.IO.File.Exists(inbox)) { skipped++; continue; }
            stored.Add(Attach(item, album, null));
            inboxes.Add(inbox);
        }

        if (stored.Count == 0)
            return Notice("None of the waiting photos could be added: their files are missing or the album is full.");

        try
        {
            await db.SaveChangesAsync();
        }
        catch
        {
            stored.ForEach(TryDelete);
            throw;
        }
        inboxes.ForEach(TryDelete);
        TempData["Notice"] = $"Approved {stored.Count} photo(s)"
            + (skipped > 0 ? $"; {skipped} could not be added (missing file or the album is full)." : ".")
            + (creating ? " The new album is private until you publish it." : "");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Reject(string id)
    {
        var item = await db.SocialImportPhotos.SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return NotFound();
        if (item.Status != SocialImportStatus.Pending) return AlreadyReviewed();
        item.Status = SocialImportStatus.Rejected;
        item.ReviewedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TryDelete(InboxFile(item));
        return Notice("Photo rejected. The post will not be collected again.");
    }

    private IActionResult Notice(string message)
    {
        TempData["Notice"] = message;
        return RedirectToAction(nameof(Index));
    }

    private IActionResult AlreadyReviewed() => Notice("That photo has already been reviewed.");

    private string InboxFile(SocialImportPhoto item) => Path.Combine(importer.InboxPath, Path.GetFileName(item.File));

    /// <summary>The chosen album, or a new one; a null album carries the message to show the admin.</summary>
    private async Task<(GalleryAlbum? Album, string? Error, bool Created)> ResolveAlbumAsync(string? albumId, string? title, SocialImportPhoto sample)
    {
        if (!string.IsNullOrWhiteSpace(albumId))
        {
            var existing = await db.GalleryAlbums.Include(x => x.Photos).SingleOrDefaultAsync(x => x.Id == albumId);
            if (existing is null)
                return (null, "That album no longer exists. Choose another album, or leave the box empty for a new one.", false);
            if (existing.Photos.Count >= GalleryController.MaxPhotosPerAlbum)
                return (null, $"That album already holds {GalleryController.MaxPhotosPerAlbum} photos. Choose another album.", false);
            return (existing, null, false);
        }

        var name = string.IsNullOrWhiteSpace(title)
            ? $"{SocialImportSource.Label(sample.Source)} photos · {sample.PostedUtc:dd MMM yyyy}"
            : title.Trim();
        if (name.Length > 120) return (null, "The new album title must be 120 characters or fewer.", true);

        var album = new GalleryAlbum
        {
            Title = name,
            Description = $"Photos shared on the church's {SocialImportSource.Label(sample.Source)} page.",
            Date = DateTime.SpecifyKind(sample.PostedUtc.Date.AddHours(-1), DateTimeKind.Utc),
            Published = false
        };
        album.Slug = GallerySlug.Create(name, sample.PostedUtc.Date, album.Id);
        db.GalleryAlbums.Add(album);
        return (album, null, true);
    }

    /// <summary>Copies the reviewed file into the gallery and adds its gallery photo; returns the new path.</summary>
    private string Attach(SocialImportPhoto item, GalleryAlbum album, string? caption)
    {
        Directory.CreateDirectory(store.DirectoryPath);
        var name = Guid.NewGuid().ToString("N") + Path.GetExtension(item.File);
        var target = Path.Combine(store.DirectoryPath, name);
        System.IO.File.Copy(InboxFile(item), target);

        var text = (string.IsNullOrWhiteSpace(caption) ? item.Caption ?? "" : caption).Trim();
        if (text.Length > 300) text = text[..300];
        var photo = new GalleryPhoto
        {
            AlbumId = album.Id,
            File = name,
            Caption = text,
            AltText = text.Length > 0 ? text : $"Photo shared on the church's {SocialImportSource.Label(item.Source)} page.",
            SortOrder = album.Photos.Count == 0 ? 0 : album.Photos.Max(x => x.SortOrder) + 1
        };
        album.Photos.Add(photo);
        album.CoverPhotoId ??= photo.Id;

        item.Status = SocialImportStatus.Approved;
        item.ReviewedUtc = DateTime.UtcNow;
        item.AlbumId = album.Id;
        item.PhotoId = photo.Id;
        return target;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A locked file stays behind; the database row is already saved either way.
        }
    }
}
