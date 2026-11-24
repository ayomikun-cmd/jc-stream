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
/// The deploy never deletes uploads, but nothing on a shared host is a second copy: this is how the church
/// keeps one somewhere else.
/// </summary>
[Area("Admin"), Authorize]
public sealed class BackupController(MediaDbContext db, IWebHostEnvironment environment, GalleryStore gallery) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "Backups";
        ViewBag.Services = await db.Services.CountAsync();
        ViewBag.Albums = await db.GalleryAlbums.CountAsync();
        ViewBag.Photos = await db.GalleryPhotos.CountAsync();
        ViewBag.Testimonies = await db.Testimonies.CountAsync();
        ViewBag.Requests = await db.VisitorRequests.CountAsync();
        ViewBag.AudioFiles = CountFiles(Path.Combine(environment.ContentRootPath, "App_Data", "recordings"), "*.mp3");
        ViewBag.GalleryFiles = CountFiles(gallery.DirectoryPath, "*.*");
        ViewBag.PosterFiles = CountFiles(Path.Combine(environment.WebRootPath, "images", "messages"), "*.*");
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Download()
    {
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
                AddFolder(zip, Path.Combine(environment.ContentRootPath, "App_Data", "recordings"), "App_Data/recordings");
                AddFolder(zip, gallery.DirectoryPath, "App_Data/Gallery");
                AddFolder(zip, Path.Combine(environment.WebRootPath, "images", "messages"), "wwwroot/images/messages");

                var manifest = zip.CreateEntry("manifest.json", CompressionLevel.Optimal);
                await using var stream = manifest.Open();
                await JsonSerializer.SerializeAsync(stream, new
                {
                    createdUtc = DateTime.UtcNow,
                    app = "RCCG Jesus Covenant",
                    note = "content.json holds the database content; the folders hold the uploaded files. Keep this file private.",
                    counts = new
                    {
                        services = await db.Services.CountAsync(),
                        albums = await db.GalleryAlbums.CountAsync(),
                        photos = await db.GalleryPhotos.CountAsync(),
                        testimonies = await db.Testimonies.CountAsync(),
                        requests = await db.VisitorRequests.CountAsync()
                    }
                });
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

    private static int CountFiles(string folder, string pattern)
    {
        try { return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, pattern).Count() : 0; }
        catch (IOException) { return 0; }
        catch (UnauthorizedAccessException) { return 0; }
    }

    private static void AddFolder(ZipArchive zip, string folder, string prefix)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            try
            {
                var info = new FileInfo(file);
                if (info.Length == 0) continue;
                zip.CreateEntryFromFile(file, $"{prefix}/{Path.GetFileName(file)}", CompressionLevel.NoCompression);
            }
            catch (IOException) { /* a file open in a player: skip it, the next backup will carry it */ }
            catch (UnauthorizedAccessException) { }
        }
    }
}
