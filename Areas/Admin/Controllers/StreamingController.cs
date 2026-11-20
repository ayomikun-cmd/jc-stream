using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public class StreamingController : Controller
{
    private readonly MediaDbContext db;
    public StreamingController(MediaDbContext db) => this.db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.ChurchLiveAudioUrl = (await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1))?.ChurchLiveAudioUrl;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> SaveChurchAudio(string? churchLiveAudioUrl)
    {
        if (!new HttpsUrlAttribute().IsValid(churchLiveAudioUrl))
        {
            TempData["Error"] = "Enter a full HTTPS stream URL, or leave it blank.";
            return RedirectToAction(nameof(Index));
        }

        // The migration seeds row 1; recreate it if it is ever missing so a save cannot fail.
        var settings = await db.SiteSettings.FirstOrDefaultAsync(x => x.Id == 1) ?? db.SiteSettings.Add(new SiteSetting()).Entity;
        settings.ChurchLiveAudioUrl = string.IsNullOrWhiteSpace(churchLiveAudioUrl) ? null : churchLiveAudioUrl.Trim();
        await db.SaveChangesAsync();
        TempData["Notice"] = string.IsNullOrWhiteSpace(settings.ChurchLiveAudioUrl)
            ? "Church audio stream cleared."
            : "Church audio stream saved.";
        return RedirectToAction(nameof(Index));
    }
}
