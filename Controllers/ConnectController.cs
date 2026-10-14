using CovenantMedia.Models;
using CovenantMedia.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Controllers;

[Route("Connect")]
public sealed class ConnectController(MediaDbContext db, CovenantMedia.Services.VisitorNotificationService notifications) : Controller
{
    [HttpGet("NewHere")]
    public IActionResult NewHere(bool prayer = false) => View(new NewHereInput { HasPrayerRequest = prayer });

    [HttpPost("NewHere"), EnableRateLimiting("public-forms")]
    public async Task<IActionResult> NewHere(NewHereInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.Website)) return RedirectToAction(nameof(Thanks));
        if (!ModelState.IsValid) return View(input);
        db.VisitorRequests.Add(new VisitorRequest {
            Name = input.Name.Trim(), Phone = input.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim(),
            Message = string.IsNullOrWhiteSpace(input.Message) ? null : input.Message.Trim(),
            IsFirstTime = input.IsFirstTime, GaveLifeToChrist = input.GaveLifeToChrist,
            WantsToJoin = input.WantsToJoin, HasPrayerRequest = input.HasPrayerRequest,
            WantsCounselling = input.WantsCounselling, NeedsWelfareSupport = input.NeedsWelfareSupport,
            WantsMembershipInformation = input.WantsMembershipInformation, CreatedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await notifications.SendNewRequestAlertAsync();
        return RedirectToAction(nameof(Thanks));
    }

    [HttpGet("Prayer")]
    public IActionResult Prayer() => View(new PrayerRequestInput());

    [HttpPost("Prayer"), EnableRateLimiting("public-forms")]
    public async Task<IActionResult> Prayer(PrayerRequestInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.Website)) return RedirectToAction(nameof(Thanks));
        if (!ModelState.IsValid) return View(input);
        db.VisitorRequests.Add(new VisitorRequest {
            Name = input.Name.Trim(), Phone = input.Phone?.Trim() ?? "",
            Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim(),
            Message = input.Message.Trim(),
            HasPrayerRequest = true, CreatedUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await notifications.SendNewRequestAlertAsync();
        return RedirectToAction(nameof(Thanks));
    }

    [HttpGet("Thanks")]
    public IActionResult Thanks() => View();
}
