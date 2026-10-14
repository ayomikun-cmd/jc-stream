using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Areas.Admin.Controllers;
[Area("Admin"),Authorize]
public class ServicesController(MediaDbContext db, CovenantMedia.Services.LivePushNotificationService pushNotifications) : Controller
{
 public async Task<IActionResult> Index() => View(await db.Services.AsNoTracking().Include(x=>x.Speaker).OrderByDescending(x=>x.StartsAtUtc).ToListAsync());
 public async Task<IActionResult> Create() { await Lists(); return View("Edit", new Service { StartsAtUtc = DateTime.UtcNow }); }
 [HttpGet] public async Task<IActionResult> Edit(int id) { var item=await db.Services.FindAsync(id); if(item is null)return NotFound(); await Lists(); return View(item); }
 [HttpPost] public Task<IActionResult> Create([FromForm(Name="StartsAtWat")] DateTime? startsAtWat,[Bind("Title,Description,AudioOnly,MessageDraft,Transcript,Scripture,StartsAtUtc,SpeakerId,SeriesId,IsPublished,IsLive,LiveVideoUrl,LiveAudioUrl,VideoRecordingUrl,AudioRecordingUrl,ThumbnailUrl")] Service input) { input.StartsAtUtc=startsAtWat.HasValue?DateTime.SpecifyKind(startsAtWat.Value.AddHours(-1),DateTimeKind.Utc):default; return Save(input,null); }
 [HttpPost] public Task<IActionResult> Edit(int id,[FromForm(Name="StartsAtWat")] DateTime? startsAtWat,[Bind("Title,Description,AudioOnly,MessageDraft,Transcript,Scripture,StartsAtUtc,SpeakerId,SeriesId,IsPublished,IsLive,LiveVideoUrl,LiveAudioUrl,VideoRecordingUrl,AudioRecordingUrl,ThumbnailUrl,RowVersion")] Service input) { input.StartsAtUtc=startsAtWat.HasValue?DateTime.SpecifyKind(startsAtWat.Value.AddHours(-1),DateTimeKind.Utc):default; return Save(input,id); }
 private async Task<IActionResult> Save(Service input,int? id)
 {
  input.Id=id??0;
  var nowUtc = DateTime.UtcNow;
  var wasLive = id.HasValue && await db.Services.AsNoTracking().AnyAsync(x=>x.Id==id.Value && x.IsLive && x.StartsAtUtc<=nowUtc && x.StartsAtUtc>=nowUtc.AddHours(-5));
  if(input.StartsAtUtc==default)ModelState.AddModelError("StartsAtUtc","Choose the service date and time.");
  if(input.IsLive && !input.IsPublished)ModelState.AddModelError("IsLive","Publish the service before marking it live.");
  if(input.IsLive && await db.Services.AnyAsync(x=>x.IsLive && x.IsPublished && x.StartsAtUtc<=nowUtc && x.StartsAtUtc>=nowUtc.AddHours(-5) && x.Id!=input.Id))ModelState.AddModelError("IsLive","Another service is live. End that service first.");
  if(input.SpeakerId.HasValue && !await db.Speakers.AnyAsync(x=>x.Id==input.SpeakerId))ModelState.AddModelError("SpeakerId","Choose an existing speaker.");
  if(input.SeriesId.HasValue && !await db.Series.AnyAsync(x=>x.Id==input.SeriesId))ModelState.AddModelError("SeriesId","Choose an existing series.");
  if(ModelState.IsValid)
  {
   if (input.IsLive)
    await db.Services.Where(x=>x.IsLive && x.Id!=input.Id && (!x.IsPublished || x.StartsAtUtc>nowUtc || x.StartsAtUtc<nowUtc.AddHours(-5)))
     .ExecuteUpdateAsync(update=>update.SetProperty(x=>x.IsLive,false));
   if(id.HasValue)
   {
    var existing=await db.Services.FindAsync(id.Value); if(existing is null)return NotFound();
    db.Entry(existing).CurrentValues.SetValues(input);
    db.Entry(existing).Property(x=>x.RowVersion).OriginalValue=input.RowVersion;
   }
   else db.Services.Add(input);
   try
   {
    await db.SaveChangesAsync();
    if (input.IsLive && !wasLive) await pushNotifications.NotifyLiveAsync(input.Title);
    TempData["Notice"]="Service saved."; return RedirectToAction(nameof(Index));
   }
   catch(DbUpdateConcurrencyException) { ModelState.AddModelError("","This service changed in another session. Reload the page before saving again."); }
   catch(DbUpdateException) { ModelState.AddModelError("","Unable to save. Check whether another service was marked live, then retry."); }
  }
  await Lists(); return View("Edit",input);
 }
 private async Task Lists() { ViewBag.Speakers=new SelectList(await db.Speakers.OrderBy(x=>x.Name).ToListAsync(),"Id","Name"); ViewBag.Series=new SelectList(await db.Series.OrderBy(x=>x.Title).ToListAsync(),"Id","Title"); }
}

