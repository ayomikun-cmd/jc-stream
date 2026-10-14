using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class PastorController(MediaDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await db.PastorProfiles.OrderBy(x => x.Id).FirstOrDefaultAsync() ?? new PastorProfile { Id = 1 });

    [HttpPost]
    public async Task<IActionResult> Save([Bind("Id,Name,Role,Biography,PhotoUrl")] PastorProfile input)
    {
        input.Name = input.Name?.Trim() ?? "";
        input.Role = input.Role?.Trim() ?? "";
        input.Biography = input.Biography?.Trim() ?? "";
        input.PhotoUrl = string.IsNullOrWhiteSpace(input.PhotoUrl) ? null : input.PhotoUrl.Trim();
        if (!ModelState.IsValid) return View("Index", input);
        var existing = await db.PastorProfiles.FindAsync(input.Id == 0 ? 1 : input.Id);
        if (existing is null) { input.Id = 1; db.PastorProfiles.Add(input); }
        else { existing.Name = input.Name; existing.Role = input.Role; existing.Biography = input.Biography; existing.PhotoUrl = input.PhotoUrl; }
        await db.SaveChangesAsync();
        TempData["Notice"] = "Pastor profile saved.";
        return RedirectToAction(nameof(Index));
    }
}
