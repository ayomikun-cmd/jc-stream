using CovenantMedia.Models;
using CovenantMedia.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class VisitorsController(MediaDbContext db) : Controller
{
    public async Task<IActionResult> Index(VisitorRequestStatus? status)
    {
        var query = db.VisitorRequests.AsNoTracking();
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        ViewBag.NewCount = await db.VisitorRequests.CountAsync(x => x.Status == VisitorRequestStatus.New);
        ViewBag.Status = status;
        return View(await query.OrderBy(x => x.Status).ThenByDescending(x => x.CreatedUtc).Take(200).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(string id, VisitorRequestStatus status)
    {
        if (!Enum.IsDefined(status)) return BadRequest();
        var item = await db.VisitorRequests.FindAsync(id);
        if (item is null) return NotFound();
        item.Status = status;
        await db.SaveChangesAsync();
        TempData["Notice"] = "Request updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var item = await db.VisitorRequests.FindAsync(id);
        if (item is null) return NotFound();
        db.VisitorRequests.Remove(item);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Request deleted.";
        return RedirectToAction(nameof(Index));
    }
}
