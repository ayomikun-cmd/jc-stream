using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
namespace CovenantMedia.Controllers;
public class HomeController(MediaDbContext db) : Controller
{
 private static PastorProfile DefaultPastor() => new()
 {
  Id = 1,
  Name = "Dr. Morakinyo Oloyede",
  Role = "Pastor-in-Charge of Zone, RCCG Jesus Covenant",
  Biography = "An author, pastor, mentor and teacher of the Word, Dr. Oloyede is a visionary leader and a soldier of Christ, serving the church through the gospel of Jesus Christ.",
  PhotoUrl = "/images/pastor-morakinyo-oloyede.jpg"
 };

 public async Task<IActionResult> Index()
 {
  var next = CovenantMedia.Services.UpcomingServiceScheduler.Next(DateTime.UtcNow);
  // Public event cards disappear when their WAT calendar date begins.
  var firstUpcomingEventUtc = DateTime.SpecifyKind(DateTime.UtcNow.AddHours(1).Date.AddDays(1).AddHours(-1), DateTimeKind.Utc);
  ViewBag.NextServiceName = next.Name;
  ViewBag.NextServiceUtc = new DateTimeOffset(next.StartsAtUtc, TimeSpan.Zero).ToString("O");
 return View(new HomeViewModel {
   LiveService=await db.Services.AsNoTracking().Where(x=>x.IsPublished && x.IsLive && x.StartsAtUtc<=DateTime.UtcNow && x.StartsAtUtc>=DateTime.UtcNow.AddHours(-5)).SingleOrDefaultAsync(),
   Recordings=await db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series).Where(x=>x.IsPublished && !x.IsLive).OrderByDescending(x=>x.StartsAtUtc).Take(3).ToListAsync(),
   Events=await db.EventAnnouncements.AsNoTracking().Where(x=>x.IsPublished && x.StartsAtUtc>=firstUpcomingEventUtc).OrderBy(x=>x.StartsAtUtc).Take(3).ToListAsync(),
   Pastor=await db.PastorProfiles.AsNoTracking().OrderBy(x=>x.Id).FirstOrDefaultAsync() ?? DefaultPastor()
  });
 }
 public async Task<IActionResult> About() => View(await db.PastorProfiles.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync() ?? DefaultPastor());
 public IActionResult FAQ() => View();
 public async Task<IActionResult> Ministries() => View(await db.MinistryGroups.AsNoTracking().Where(x => x.IsPublished).OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name).ToListAsync());
 public async Task<IActionResult> Events()
 {
  // Hide an event once its WAT date begins, even if its start time is later that day.
  var firstUpcomingEventUtc = DateTime.SpecifyKind(DateTime.UtcNow.AddHours(1).Date.AddDays(1).AddHours(-1), DateTimeKind.Utc);
  return View(await db.EventAnnouncements.AsNoTracking()
   .Where(x => x.IsPublished && x.StartsAtUtc >= firstUpcomingEventUtc)
   .OrderBy(x => x.StartsAtUtc).Take(100).ToListAsync());
 }
 public async Task<IActionResult> Give() => View(await db.GivingAccounts.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder).ThenBy(x => x.BankName).ToListAsync());
 public IActionResult GivingThankYou() => View();
 public IActionResult Error() => View(new ErrorViewModel { RequestId=Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
