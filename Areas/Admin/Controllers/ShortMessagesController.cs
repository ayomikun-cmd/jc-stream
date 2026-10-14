using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class ShortMessagesController(MediaDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(await db.PastoralMessages.AsNoTracking().OrderByDescending(x => x.PostedAtUtc).ThenBy(x => x.Title).ToListAsync());

    [HttpGet]
    public IActionResult Create() => View("Edit", new PastoralMessage
    {
        Id = Guid.NewGuid().ToString("N"),
        PostedOn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(1))
    });

    public async Task<IActionResult> Edit(string id)
    {
        var item = await db.PastoralMessages.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    public async Task<IActionResult> Save([Bind("Id,Title,ScriptureReference,ScriptureText,Message,PostedOn,IsPublished")] PastoralMessage item)
    {
        // A missing hidden ID should not make a new message fail validation.
        // Generate it before validation and clear the posted blank ModelState value.
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            item.Id = Guid.NewGuid().ToString("N");
            ModelState.Remove(nameof(item.Id));
        }

        item.Title = item.Title?.Trim() ?? "";
        item.ScriptureReference = string.IsNullOrWhiteSpace(item.ScriptureReference) ? null : item.ScriptureReference.Trim();
        item.ScriptureText = item.ScriptureText?.Trim() ?? "";
        item.Message = item.Message?.Trim() ?? "";
        if (!ModelState.IsValid) return View("Edit", item);
        var existing = await db.PastoralMessages.FindAsync(item.Id);
        if (existing is null)
        {
            db.PastoralMessages.Add(item);
        }
        else
        {
            existing.Title = item.Title; existing.ScriptureReference = item.ScriptureReference; existing.ScriptureText = item.ScriptureText;
            existing.Message = item.Message; existing.PostedAtUtc = item.PostedAtUtc; existing.IsPublished = item.IsPublished;
        }
        await db.SaveChangesAsync();
        TempData["Notice"] = item.IsPublished ? "Short message published." : "Short message saved as a draft.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var item = await db.PastoralMessages.FindAsync(id);
        if (item is null) return NotFound();
        db.PastoralMessages.Remove(item);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Short message removed.";
        return RedirectToAction(nameof(Index));
    }
}
