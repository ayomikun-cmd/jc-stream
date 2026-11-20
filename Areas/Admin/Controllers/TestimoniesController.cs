using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class TestimoniesController(MediaDbContext db) : Controller
{
    public async Task<IActionResult> Index(bool pendingOnly = false)
    {
        ViewBag.PendingOnly = pendingOnly;
        ViewBag.PendingCount = await db.Testimonies.CountAsync(x => !x.IsApproved);
        var query = db.Testimonies.AsNoTracking();
        if (pendingOnly) query = query.Where(x => !x.IsApproved);
        return View(await query.OrderByDescending(x => x.CreatedUtc).Take(200).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> SetApproval(string id, bool approved)
    {
        var item = await db.Testimonies.FindAsync(id);
        if (item is null) return NotFound();
        if (approved && !item.ConsentToPublish) return BadRequest();
        item.IsApproved = approved;
        await db.SaveChangesAsync();
        TempData["Notice"] = approved ? "Testimony approved and published." : "Testimony removed from the public page.";
        // The public testimonies controller has an attribute route ([Route("Testimonies")]) that wins URL
        // generation for "Index", so the area has to be stated explicitly to stay in the admin screens.
        return RedirectToAction(nameof(Index), new { area = "Admin" });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var item = await db.Testimonies.FindAsync(id);
        if (item is null) return NotFound();
        db.Testimonies.Remove(item);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Testimony deleted.";
        return RedirectToAction(nameof(Index), new { area = "Admin" });
    }
}
