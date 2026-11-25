using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Controllers;

[Route("Testimonies")]
public sealed class TestimoniesController(MediaDbContext db, CovenantMedia.Services.TeamNotifier team) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await db.Testimonies.AsNoTracking().Where(x => x.IsApproved && x.ConsentToPublish).OrderByDescending(x => x.CreatedUtc).Take(30).ToListAsync());

    [HttpGet("Share")]
    public IActionResult Share() => View(new TestimonySubmissionInput());

    [HttpPost("Share"), EnableRateLimiting("public-forms")]
    public async Task<IActionResult> Share(TestimonySubmissionInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.Website)) return RedirectToAction(nameof(Thanks));
        if (!ModelState.IsValid) return View(input);
        db.Testimonies.Add(new Testimony { PublicDisplayName = string.IsNullOrWhiteSpace(input.PublicDisplayName) ? null : input.PublicDisplayName.Trim(), Story = input.Story.Trim(), ConsentToPublish = input.ConsentToPublish, IsApproved = false, CreatedUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();
        // Same optional SMTP as the visitor and prayer forms; the story itself stays in the admin area.
        await team.SendAsync("A new testimony is waiting for review",
            "A testimony was shared on the website. It stays hidden until a church administrator reviews and approves it. Sign in to the media team, open Testimonies, and approve or delete it.");
        return RedirectToAction(nameof(Thanks));
    }

    [HttpGet("Thanks")]
    public IActionResult Thanks() => View();
}
