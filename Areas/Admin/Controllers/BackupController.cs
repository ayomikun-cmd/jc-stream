using System.IO.Compression;
using System.Text.Json;
using CovenantMedia.Data;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

/// <summary>
/// Downloads one zip holding every kind of content plus the uploaded audio, gallery photos and posters.
/// The files come from the media store (Vercel Blob in production), so the archive is complete even though the
/// container's own disk is empty.
/// </summary>
[Area("Admin"), Authorize]
public sealed class BackupController(MediaDbContext db, IMediaStorage storage) : Controller
{
    public async Task<IActionResult> Index()
    {
        var token = HttpContext.RequestAborted;
        ViewData["Title"] = "Backups";
        ViewBag.Services = await db.Services.CountAsync(token);
        ViewBag.Albums = await db.GalleryAlbums.CountAsync(token);
        ViewBag.Photos = await db.GalleryPhotos.CountAsync(token);
        ViewBag.Testimonies = await db.Testimonies.CountAsync(token);
        ViewBag.Requests = await db.VisitorRequests.CountAsync(token);
        ViewBag.AudioFiles = storage.CanList ? (int?)(await storage.ListAsync(MediaKeys.Recordings, token)).Count : null;
        ViewBag.GalleryFiles = storage.CanList ? (int?)(await storage.ListAsync(MediaKeys.Gallery, token)).Count : null;
        ViewBag.PosterFiles = storage.CanList ? (int?)(await storage.ListAsync(MediaKeys.Posters, token)).Count : null;
        ViewBag.Storage = storage.IsRemote ? "Vercel Blob" : "this server's disk";
        ViewBag.StorageCanList = storage.CanList;
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Download()
    {
        // Do not produce a misleading "full" archive when Blob credentials are missing: ListAsync would
        // otherwise return an empty set and the zip would silently omit all remote media.
        if (!storage.CanList)
        {
            TempData["Notice"] = "A full backup is unavailable because the media store cannot be listed. Connect the Blob store to the project (or set a read-write token), then try again.";
            return RedirectToAction(nameof(Index));
        }
        var token = HttpContext.RequestAborted;
        var name = $"jc-stream-backup-{DateTime.UtcNow:yyyy-MM-dd-HHmm}.zip";
        // The archive is built in a temporary file first: ZipArchive writes synchronously, which Kestrel
        // refuses to do on the response body. The file is removed when the download finishes.
        var archivePath = Path.Combine(Path.GetTempPath(), "jc-stream-backup-" + Guid.NewGuid().ToString("N") + ".zip");
        var contentFile = Path.Combine(Path.GetTempPath(), "jc-stream-content-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            await ContentBackup.ExportAsync(db, contentFile);
            await using (var output = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                zip.CreateEntryFromFile(contentFile, "content.json", CompressionLevel.Optimal);
                await AddStoredAsync(zip, storage, MediaKeys.Recordings, "App_Data/recordings", token);
                await AddStoredAsync(zip, storage, MediaKeys.Gallery, "App_Data/Gallery", token);
                await AddStoredAsync(zip, storage, MediaKeys.Posters, "wwwroot/images/messages", token);
                await AddStoredAsync(zip, storage, MediaKeys.Events, "wwwroot/images/events", token);

                var manifest = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
                await using var stream = manifest.Open();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    createdUtc = DateTime.UtcNow,
                    app = "RCCG Jesus Covenant",
                    storage = storage.IsRemote ? "vercel-blob" : "disk",
                    note = "content.json holds the database content; the folders hold the uploaded files. Keep this file private.",
                    counts = new
                    {
                        services = await db.Services.CountAsync(token),
                        albums = await db.GalleryAlbums.CountAsync(token),
                        photos = await db.GalleryPhotos.CountAsync(token),
                        testimonies = await db.Testimonies.CountAsync(token),
                        requests = await db.VisitorRequests.CountAsync(token)
                    }
                }, cancellationToken: token);
            }
        }
        catch
        {
            try { if (System.IO.File.Exists(archivePath)) System.IO.File.Delete(archivePath); } catch (IOException) { }
            throw;
        }
        finally
        {
            try { if (System.IO.File.Exists(contentFile)) System.IO.File.Delete(contentFile); } catch (IOException) { }
        }

        Response.Headers.CacheControl = "no-store";
        var download = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
            FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        return File(download, "application/zip", name);
    }

    /// <summary>Copies every stored file under a prefix into the archive; one unreadable file never sinks the rest.</summary>
    private static async Task AddStoredAsync(ZipArchive zip, IMediaStorage storage, string prefix, string folder, CancellationToken token)
    {
        foreach (var fileName in await storage.ListAsync(prefix, token))
        {
            await using var source = await storage.OpenAsync(prefix + fileName, token);
            if (source is null) continue;
            var entry = zip.CreateEntry($"{folder}/{fileName}", CompressionLevel.NoCompression);
            await using var entryStream = entry.Open();
            await source.CopyToAsync(entryStream, token);
        }
    }
}
