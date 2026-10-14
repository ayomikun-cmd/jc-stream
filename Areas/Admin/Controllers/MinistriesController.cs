using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class MinistriesController(MediaDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(await db.MinistryGroups.AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name).ToListAsync());

    [HttpGet]
    public IActionResult Create() => View("Edit", new MinistryGroup { IsPublished = true });

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await db.MinistryGroups.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Save([Bind("Id,Name,Description,MeetingInfo,MoreInfoUrl,DisplayOrder,IsPublished")] MinistryGroup input)
    {
        input.Name = input.Name?.Trim() ?? "";
        input.Description = input.Description?.Trim() ?? "";
        input.MeetingInfo = string.IsNullOrWhiteSpace(input.MeetingInfo) ? null : input.MeetingInfo.Trim();
        input.MoreInfoUrl = string.IsNullOrWhiteSpace(input.MoreInfoUrl) ? null : input.MoreInfoUrl.Trim();
        if (!ModelState.IsValid) return View("Edit", input);
        if (input.Id == 0) db.MinistryGroups.Add(input);
        else
        {
            var existing = await db.MinistryGroups.FindAsync(input.Id);
            if (existing is null) return NotFound();
            existing.Name = input.Name; existing.Description = input.Description; existing.MeetingInfo = input.MeetingInfo;
            existing.MoreInfoUrl = input.MoreInfoUrl; existing.DisplayOrder = input.DisplayOrder; existing.IsPublished = input.IsPublished;
        }
        await db.SaveChangesAsync();
        TempData["Notice"] = "Ministry saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.MinistryGroups.FindAsync(id);
        if (item is null) return NotFound();
        db.MinistryGroups.Remove(item);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Ministry removed.";
        return RedirectToAction(nameof(Index));
    }
}
