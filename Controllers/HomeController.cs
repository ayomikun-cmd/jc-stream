using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
namespace CovenantMedia.Controllers;
public class HomeController(MediaDbContext db, CovenantMedia.Services.LiveServiceResolver live) : Controller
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
  var nowUtc = DateTime.UtcNow;
  var next = CovenantMedia.Services.UpcomingServiceScheduler.Next(nowUtc);
  // Live comes from the media team's switch, or from the weekly schedule when nobody pressed it; see
  // Services/LiveServiceResolver.cs. A service shown live that way must not also appear as a recording.
  var liveState = await live.ResolveAsync(nowUtc);
  ViewBag.NextServiceName = next.Name;
  // The resolver already knows the scheduled window, so the progress line does not compute the schedule again.
  ViewBag.InProgressName = liveState.ScheduleName;
  ViewBag.ScheduleLive = liveState.FromSchedule;
  // The browser parses this attribute and replaces the text inside the <time>; the text itself is the WAT
  // time, so a visitor whose script never runs still reads the service time instead of a placeholder.
  ViewBag.NextServiceUtc = CovenantMedia.Services.CountdownText.Instant(next.StartsAtUtc);
  ViewBag.NextServiceWat = CovenantMedia.Services.CountdownText.WatLabel(next.StartsAtUtc);
  var liveId = liveState.Service?.Id;
 return View(new HomeViewModel {
   LiveService=liveState.Service,
   Recordings=await db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series).Where(x=>x.IsPublished && !x.IsLive && (liveId == null || x.Id != liveId)).OrderByDescending(x=>x.StartsAtUtc).Take(3).ToListAsync(),
   Events=await db.EventAnnouncements.AsNoTracking().Where(x=>x.IsPublished && (x.EndsAtUtc ?? x.StartsAtUtc.AddHours(3)) >= nowUtc).OrderBy(x=>x.StartsAtUtc).Take(3).ToListAsync(),
   Pastor=await db.PastorProfiles.AsNoTracking().OrderBy(x=>x.Id).FirstOrDefaultAsync() ?? DefaultPastor()
  });
 }
 public async Task<IActionResult> About() => View(await db.PastorProfiles.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync() ?? DefaultPastor());
 public IActionResult FAQ() => View();
 public async Task<IActionResult> Ministries() => View(await db.MinistryGroups.AsNoTracking().Where(x => x.IsPublished).OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name).ToListAsync());
 public async Task<IActionResult> Events()
 {
  // An event stays listed until it ends, or for 3 hours after it starts when no end time is set.
  var nowUtc = DateTime.UtcNow;
  return View(await db.EventAnnouncements.AsNoTracking()
   .Where(x => x.IsPublished && (x.EndsAtUtc ?? x.StartsAtUtc.AddHours(3)) >= nowUtc)
   .OrderBy(x => x.StartsAtUtc).Take(100).ToListAsync());
 }
 public async Task<IActionResult> Give() => View(await db.GivingAccounts.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder).ThenBy(x => x.BankName).ToListAsync());
 public IActionResult GivingThankYou() => View();
 public IActionResult Error() => View(new ErrorViewModel { RequestId=Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
