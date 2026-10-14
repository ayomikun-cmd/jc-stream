using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class MonthlyThemeController(MediaDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var theme = await db.MonthlyThemes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1)
            ?? new MonthlyTheme { Id = 1, Theme = "Praising the God of All Flesh", ScriptureReferences = "Psalm 34:1–9" };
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
        TempData["Notice"] = "Theme of the month updated.";
        return RedirectToAction(nameof(Index));
    }
}
