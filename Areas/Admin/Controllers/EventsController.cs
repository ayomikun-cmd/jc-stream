using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class EventsController(MediaDbContext db, IWebHostEnvironment environment) : Controller
{
    private const long MaxImageBytes = 5 * 1024 * 1024;

    public async Task<IActionResult> Index() => View(await db.EventAnnouncements.AsNoTracking().OrderByDescending(x => x.StartsAtUtc).ToListAsync());

    [HttpGet]
    public IActionResult Create() => View("Edit", new EventAnnouncement { StartsAtUtc = DateTime.UtcNow.AddHours(1) });

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await db.EventAnnouncements.FindAsync(id);
        return item is null ? NotFound() : View(item);
    }

    [HttpPost]
    [RequestSizeLimit(5_500_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000)]
    public async Task<IActionResult> Save([FromForm(Name = "StartsAtWat")] DateTime? startsAtWat,
        [FromForm(Name = "EndsAtWat")] DateTime? endsAtWat,
        [Bind("Id,Title,Summary,Details,Location,MoreInfoUrl,ImageAltText,IsPublished")] EventAnnouncement input,
        IFormFile? image)
    {
        input.Title = input.Title?.Trim() ?? "";
        input.Summary = input.Summary?.Trim() ?? "";
        input.Details = string.IsNullOrWhiteSpace(input.Details) ? null : input.Details.Trim();
        input.Location = input.Location?.Trim() ?? "";
        input.MoreInfoUrl = string.IsNullOrWhiteSpace(input.MoreInfoUrl) ? null : input.MoreInfoUrl.Trim();
        input.ImageAltText = string.IsNullOrWhiteSpace(input.ImageAltText) ? null : input.ImageAltText.Trim();
        input.StartsAtUtc = startsAtWat.HasValue ? DateTime.SpecifyKind(startsAtWat.Value.AddHours(-1), DateTimeKind.Utc) : default;
        input.EndsAtUtc = endsAtWat.HasValue ? DateTime.SpecifyKind(endsAtWat.Value.AddHours(-1), DateTimeKind.Utc) : null;
        if (input.StartsAtUtc == default) ModelState.AddModelError("StartsAtWat", "Choose the event date and time.");
        if (input.EndsAtUtc.HasValue && input.EndsAtUtc <= input.StartsAtUtc) ModelState.AddModelError("EndsAtWat", "The end time must be after the start time.");
        if (image is { Length: > MaxImageBytes }) ModelState.AddModelError("image", "Choose an image under 5 MB.");
        if (image is { Length: > 0 } && !await HasAllowedImageSignatureAsync(image)) ModelState.AddModelError("image", "Choose a valid JPG, PNG or WebP image.");

        if (ModelState.IsValid)
        {
            string? previousImagePath = null;
            if (input.Id == 0) { input.CreatedUtc = DateTime.UtcNow; db.EventAnnouncements.Add(input); }
            else
            {
                var existing = await db.EventAnnouncements.FindAsync(input.Id);
                if (existing is null) return NotFound();
                previousImagePath = existing.ImagePath;
                existing.Title = input.Title; existing.Summary = input.Summary; existing.Details = input.Details;
                existing.Location = input.Location; existing.MoreInfoUrl = input.MoreInfoUrl; existing.StartsAtUtc = input.StartsAtUtc;
                existing.EndsAtUtc = input.EndsAtUtc; existing.IsPublished = input.IsPublished;
                existing.ImageAltText = input.ImageAltText ?? existing.ImageAltText;
                input = existing;
            }
            if (image is { Length: > 0 })
            {
                input.ImagePath = await SaveImageAsync(image);
                input.ImageAltText ??= $"Event flyer for {input.Title}";
            }
            await db.SaveChangesAsync();
            if (image is { Length: > 0 } && !string.IsNullOrWhiteSpace(previousImagePath)) DeleteStoredImage(previousImagePath);
            TempData["Notice"] = "Event saved.";
            return RedirectToAction(nameof(Index));
        }
        return View("Edit", input);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.EventAnnouncements.FindAsync(id);
        if (item is null) return NotFound();
        db.EventAnnouncements.Remove(item);
        await db.SaveChangesAsync();
        if (!string.IsNullOrWhiteSpace(item.ImagePath)) DeleteStoredImage(item.ImagePath);
        TempData["Notice"] = "Event deleted.";
        return RedirectToAction(nameof(Index));
    }

    private static async Task<bool> HasAllowedImageSignatureAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var count = await stream.ReadAsync(header);
        return extension switch
        {
            ".jpg" or ".jpeg" => count >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => count >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".webp" => count >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
    }

    private async Task<string> SaveImageAsync(IFormFile image)
    {
        var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var directory = Path.Combine(environment.WebRootPath, "uploads", "events");
        Directory.CreateDirectory(directory);
        await using var output = System.IO.File.Create(Path.Combine(directory, fileName));
        await image.CopyToAsync(output);
        return $"/uploads/events/{fileName}";
    }

    private void DeleteStoredImage(string imagePath)
    {
        if (!imagePath.StartsWith("/uploads/events/", StringComparison.Ordinal)) return;
        var fileName = Path.GetFileName(imagePath);
        var path = Path.Combine(environment.WebRootPath, "uploads", "events", fileName);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }
}
