using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class MonthlyThemeController(MediaDbContext db, Microsoft.Extensions.Caching.Memory.IMemoryCache cache) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var theme = await db.MonthlyThemes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1)
            ?? new MonthlyTheme { Id = 1, Theme = "Before The Heaven Open", ScriptureReferences = "1 Kings 18:41-46" };
        return View(theme);
    }

    [HttpPost]
    public async Task<IActionResult> Save(MonthlyTheme input)
    {
        input.Id = 1;
        input.Theme = input.Theme?.Trim() ?? string.Empty;
        input.ScriptureReferences = string.IsNullOrWhiteSpace(input.ScriptureReferences) ? null : input.ScriptureReferences.Trim();
        ModelState.Remove(nameof(input.UpdatedUtc));
        if (string.IsNullOrWhiteSpace(input.Theme))
            ModelState.AddModelError(nameof(input.Theme), "Enter the theme of the month.");
        if (!ModelState.IsValid) return View("Index", input);

        var theme = await db.MonthlyThemes.SingleOrDefaultAsync(x => x.Id == 1);
        if (theme is null)
        {
            theme = new MonthlyTheme { Id = 1 };
            db.MonthlyThemes.Add(theme);
        }
        theme.Theme = input.Theme;
        theme.ScriptureReferences = input.ScriptureReferences;
        theme.UpdatedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        cache.Remove("monthly-theme"); // the public pages cache the theme for a few minutes
        TempData["Notice"] = "Theme of the month updated.";
        return RedirectToAction(nameof(Index));
    }
}
