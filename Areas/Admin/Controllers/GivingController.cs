using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class GivingController(MediaDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(await db.GivingAccounts.AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.BankName).ToListAsync());

    [HttpGet]
    public IActionResult Create() => View("Edit", new GivingAccount { IsActive = true });

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var account = await db.GivingAccounts.FindAsync(id);
        return account is null ? NotFound() : View(account);
    }

    [HttpPost]
    public async Task<IActionResult> Save([Bind("Id,AccountName,BankName,AccountNumber,PaymentUrl,IsActive,DisplayOrder")] GivingAccount input)
    {
        input.AccountName = input.AccountName?.Trim() ?? "";
        input.BankName = input.BankName?.Trim() ?? "";
        input.AccountNumber = input.AccountNumber?.Trim() ?? "";
        input.PaymentUrl = string.IsNullOrWhiteSpace(input.PaymentUrl) ? null : input.PaymentUrl.Trim();
        if (!ModelState.IsValid) return View("Edit", input);

        if (input.Id == 0) db.GivingAccounts.Add(input);
        else
        {
            var existing = await db.GivingAccounts.FindAsync(input.Id);
            if (existing is null) return NotFound();
            existing.AccountName = input.AccountName;
            existing.BankName = input.BankName;
            existing.AccountNumber = input.AccountNumber;
            existing.PaymentUrl = input.PaymentUrl;
            existing.IsActive = input.IsActive;
            existing.DisplayOrder = input.DisplayOrder;
        }
        await db.SaveChangesAsync();
        TempData["Notice"] = "Giving account saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var account = await db.GivingAccounts.FindAsync(id);
        if (account is null) return NotFound();
        db.GivingAccounts.Remove(account);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Giving account removed.";
        return RedirectToAction(nameof(Index));
    }
}
