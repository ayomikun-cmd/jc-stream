using CovenantMedia.Data;
using CovenantMedia.Models;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Areas.Admin.Controllers;

/// <summary>
/// The weekly replay job: paste the public video link, choose the service, and the site attaches it, reads the
/// video's own title and saves a poster frame. It also tests stored links so a video that disappears upstream
/// is flagged here instead of leaving an empty player on the message page.
/// </summary>
[Area("Admin"), Authorize]
public class ReplaysController(MediaDbContext db, ReplayMetadataFetcher fetcher, RecordingPosterStore posters, RecordingAudioStore recordings, RecordingLinkChecker checker, LivePushNotificationService pushNotifications) : Controller
{
    public async Task<IActionResult> Index(bool broken = false)
    {
        var services = await db.Services.AsNoTracking().Include(x => x.Speaker).OrderByDescending(x => x.StartsAtUtc).ToListAsync();
        var withRecording = services.Where(x => x.HasRecording).ToList();
        ViewBag.Services = services;
        ViewBag.BrokenCount = withRecording.Count(x => x.RecordingCheckStatus == "dead");
        ViewBag.UncheckedCount = withRecording.Count(x => x.RecordingCheckStatus is null);
        ViewBag.CheckedCount = withRecording.Count(x => x.RecordingCheckStatus is not null);
        ViewBag.BrokenOnly = broken;
        return View(broken ? withRecording.Where(x => x.RecordingCheckStatus == "dead").ToList() : services);
    }

    [HttpPost, RequestSizeLimit(RecordingAudioStore.UploadLimitBytes), RequestFormLimits(MultipartBodyLengthLimit = RecordingAudioStore.MaxBytes)]
    public async Task<IActionResult> Attach(int serviceId, string? link, bool useFetchedTitle = false, bool publish = true, IFormFile? audioFile = null, string? audioLink = null)
    {
        var item = await db.Services.FindAsync(serviceId);
        if (item is null) return NotFound();

        // Read before the link is written: a service that already had a replay is not a new message, however
        // many times the team saves it again.
        var hadRecording = item.HasRecording;

        var (url, platform) = RecordingLinks.Identify(link);
        if (url.Length == 0)
        {
            TempData["Notice"] = "Paste the public Facebook or YouTube link to the replay.";
            return RedirectToAction(nameof(Index));
        }
        if (platform is not ("facebook" or "youtube"))
        {
            TempData["Notice"] = "That is not a Facebook or YouTube video link. Open the video on its page and copy the address from the browser, then paste it here.";
            return RedirectToAction(nameof(Index));
        }

        // The sermon audio is checked before anything is fetched or written, so a rejected file leaves no trace.
        if (audioFile is { Length: > 0 })
        {
            if (!recordings.IsSupported(audioFile))
            {
                TempData["Notice"] = "Choose an MP3 file for the listen-only audio.";
                return RedirectToAction(nameof(Index));
            }
            if (audioFile.Length > RecordingAudioStore.MaxBytes)
            {
                TempData["Notice"] = "That audio file is larger than 100 MB. Export the sermon at a lower bitrate.";
                return RedirectToAction(nameof(Index));
            }
        }
        var audioUrl = audioFile is { Length: > 0 } ? null : audioLink?.Trim();
        if (!string.IsNullOrEmpty(audioUrl) && !new AudioRecordingUrlAttribute().IsValid(audioUrl))
        {
            TempData["Notice"] = "The audio link must be an HTTPS MP3 address, or upload the MP3 with the field above.";
            return RedirectToAction(nameof(Index));
        }

        // A link already on another service is almost always a copy-paste slip mid-service (the 15 November
        // duplicate). Refuse it here rather than publishing the same replay twice.
        var duplicate = await db.Services.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id != item.Id
                && (x.FacebookRecordingUrl == url || x.YouTubeRecordingUrl == url || x.VideoRecordingUrl == url));
        if (duplicate is not null)
        {
            TempData["Notice"] = $"That link is already attached to “{duplicate.Title}”. Pick the service that does not have a replay yet.";
            return RedirectToAction(nameof(Index));
        }

        var metadata = await fetcher.FetchAsync(url, HttpContext.RequestAborted);
        var check = await checker.CheckAsync(url, HttpContext.RequestAborted);

        var previousPoster = item.ThumbnailUrl;
        string? poster = null;
        var posterProblem = metadata.PosterError;
        if (metadata.Poster is { Length: > 0 })
        {
            try { poster = await posters.SaveAsync(metadata.Poster, metadata.PosterContentType, metadata.Title ?? item.Title, HttpContext.RequestAborted); }
            // A host that makes wwwroot read-only must not stop the replay from being attached.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                posterProblem = "the poster image could not be written to wwwroot/images/messages on the host.";
            }
            if (poster is null && posterProblem is null) posterProblem = "the poster image was not a usable JPEG, PNG or WebP.";
        }

        // Listen-only audio: an uploaded MP3 is stored beside the service so the message can be heard without
        // the video, which is what a member on mobile data or driving uses.
        var previousAudio = item.AudioRecordingUrl;
        string? savedAudio = null;
        var audioProblem = (string?)null;
        if (audioFile is { Length: > 0 })
        {
            try { savedAudio = await recordings.SaveAsync(audioFile, metadata.Title ?? item.Title, HttpContext.RequestAborted); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                audioProblem = "the audio file could not be written to App_Data/recordings on the host.";
            }
        }

        if (platform == "facebook") item.FacebookRecordingUrl = url;
        else item.YouTubeRecordingUrl = url;

        if (useFetchedTitle && !string.IsNullOrWhiteSpace(metadata.Title))
            item.Title = metadata.Title.Length > 160 ? metadata.Title[..160] : metadata.Title;
        if (poster is not null) item.ThumbnailUrl = poster;
        if (savedAudio is not null) item.AudioRecordingUrl = savedAudio;
        else if (!string.IsNullOrEmpty(audioUrl)) item.AudioRecordingUrl = audioUrl;

        item.RecordingCheckStatus = check.Status;
        item.RecordingCheckNote = check.Note.Length > 300 ? check.Note[..300] : check.Note;
        item.RecordingCheckedAtUtc = DateTime.UtcNow;
        if (publish) item.IsPublished = true;

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            if (poster is not null) await posters.DeleteAsync(poster);
            if (savedAudio is not null) await recordings.DeleteAsync(savedAudio);
            TempData["Notice"] = "Could not save the replay. Reload the page and try again.";
            return RedirectToAction(nameof(Index));
        }

        // Only remove the old picture once the service no longer points at it, and never one another service uses.
        if (poster is not null && !string.IsNullOrWhiteSpace(previousPoster) && previousPoster != poster
            && !await db.Services.AsNoTracking().AnyAsync(x => x.ThumbnailUrl == previousPoster))
            await posters.DeleteAsync(previousPoster);
        // Same for the previous MP3, which Delete ignores when it was an external link.
        if ((savedAudio is not null || !string.IsNullOrEmpty(audioUrl)) && recordings.IsManaged(previousAudio)
            && previousAudio != item.AudioRecordingUrl
            && !await db.Services.AsNoTracking().AnyAsync(x => x.AudioRecordingUrl == previousAudio))
            await recordings.DeleteAsync(previousAudio);

        // Publishing a replay is the moment a visitor can watch it, so opted-in browsers get one alert that
        // opens this message. Only a genuinely new message is announced: a draft, a replay the service already
        // had, and an older service being backfilled all send nothing.
        var announceReplay = LivePushNotificationService.IsNewMessage(item, hadRecording, DateTime.UtcNow);
        if (announceReplay)
            await pushNotifications.NotifyReplayAsync(item.Title, Url.Action("Details", "Services", new { id = item.Id }) ?? "/Services");

        var parts = new List<string> { $"Replay attached to “{item.Title}”." };
        if (!announceReplay) parts.Add("Subscribers were not alerted because " + (!publish
            ? "the service is still a draft."
            : hadRecording ? "the service already had a replay."
            : "this service is older than a week, so the replay is archive backfill rather than a new message."));
        if (metadata.Error is not null) parts.Add(metadata.Error);
        else
        {
            if (!string.IsNullOrWhiteSpace(metadata.Title))
                parts.Add(item.Title == metadata.Title ? $"Title read from {Plural(platform)}: “{metadata.Title}”." : $"The video’s own title is “{metadata.Title}”.");
            if (poster is not null) parts.Add("Poster frame saved.");
            else if (posterProblem is not null) parts.Add($"The poster was not saved: {posterProblem}");
        }
        if (savedAudio is not null) parts.Add("Listen-only audio saved, so the message can be heard without the video.");
        else if (!string.IsNullOrEmpty(audioUrl)) parts.Add("Listen-only audio link saved.");
        else if (audioProblem is not null) parts.Add($"The audio was not saved: {audioProblem}");
        parts.Add(check.Dead ? $"⚠ {check.Note} The link is now flagged as broken." : check.Ok ? "Link tested and working." : $"Link not verified: {check.Note}");
        TempData["Notice"] = string.Join(" ", parts);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Clears a service's recording link from this list, so a link that stopped working can be removed without
    /// opening the full service editor. The service, its audio and its poster picture are left alone.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Remove(int serviceId, bool broken = false)
    {
        // While the broken filter is on, stay there so the next flagged row can be cleared too.
        IActionResult Back() => broken ? RedirectToAction(nameof(Index), new { broken = true }) : RedirectToAction(nameof(Index));

        var item = await db.Services.FindAsync(serviceId);
        if (item is null) return NotFound();
        if (!item.HasRecording)
        {
            TempData["Notice"] = "That service has no replay link to remove.";
            return Back();
        }

        var platform = !string.IsNullOrWhiteSpace(item.FacebookRecordingUrl) ? "Facebook"
            : !string.IsNullOrWhiteSpace(item.YouTubeRecordingUrl) ? "YouTube" : "video file";

        item.FacebookRecordingUrl = null;
        item.YouTubeRecordingUrl = null;
        item.VideoRecordingUrl = null;
        item.RecordingCheckedAtUtc = null;
        item.RecordingCheckStatus = null;
        item.RecordingCheckNote = null;

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            TempData["Notice"] = "Could not remove the replay link. Reload the page and try again.";
            return Back();
        }

        TempData["Notice"] = $"Replay link removed from “{item.Title}”. The {platform} link is cleared, so the service shows no video. Its audio and poster picture are unchanged.";
        return Back();
    }

    /// <summary>Tests every stored recording link and flags the ones that no longer play.</summary>
    [HttpPost]
    public async Task<IActionResult> CheckAll()
    {
        var items = await db.Services
            .Where(x => x.FacebookRecordingUrl != null || x.YouTubeRecordingUrl != null || x.VideoRecordingUrl != null)
            .OrderByDescending(x => x.StartsAtUtc).Take(60).ToListAsync();
        if (items.Count == 0)
        {
            TempData["Notice"] = "No service has a recording link yet.";
            return RedirectToAction(nameof(Index));
        }

        var gate = new SemaphoreSlim(4);
        var results = await Task.WhenAll(items.Select(async item =>
        {
            await gate.WaitAsync();
            try
            {
                var url = !string.IsNullOrWhiteSpace(item.FacebookRecordingUrl) ? item.FacebookRecordingUrl!
                    : !string.IsNullOrWhiteSpace(item.YouTubeRecordingUrl) ? item.YouTubeRecordingUrl!
                    : item.VideoRecordingUrl!;
                return (item, check: await checker.CheckAsync(url, HttpContext.RequestAborted));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return (item, check: new RecordingCheck("unknown", "Could not reach the link from the church website."));
            }
            finally { gate.Release(); }
        }));

        var now = DateTime.UtcNow;
        foreach (var (item, check) in results)
        {
            item.RecordingCheckStatus = check.Status;
            item.RecordingCheckNote = check.Note.Length > 300 ? check.Note[..300] : check.Note;
            item.RecordingCheckedAtUtc = now;
        }
        await db.SaveChangesAsync();

        var dead = results.Count(x => x.check.Dead);
        var unknown = results.Count(x => x.check.Status == "unknown");
        TempData["Notice"] = dead > 0
            ? $"{results.Length} links checked. {dead} no longer play — see the flagged rows below and replace or remove their link."
            : unknown > 0
                ? $"{results.Length} links checked. None are confirmed broken, but {unknown} could not be verified from the church website."
                : $"All {results.Length} recording links still play.";
        return RedirectToAction(nameof(Index));
    }

    private static string Plural(string platform) => platform == "facebook" ? "Facebook" : "YouTube";
}
