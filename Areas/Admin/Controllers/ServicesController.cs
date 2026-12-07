using CovenantMedia.Data;
using CovenantMedia.Models;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Areas.Admin.Controllers;
[Area("Admin"),Authorize]
public class ServicesController(MediaDbContext db, CovenantMedia.Services.LivePushNotificationService pushNotifications, CovenantMedia.Services.RecordingAudioStore sermonAudio) : Controller
{
 public async Task<IActionResult> Index()
 {
  ViewBag.NewVisitors = await db.VisitorRequests.CountAsync(x=>x.Status==VisitorRequestStatus.New);
  ViewBag.PendingTestimonies = await db.Testimonies.CountAsync(x=>!x.IsApproved);
  // A replay whose link stopped working, found by the background check; the badge saves opening Replays to see it.
  ViewBag.BrokenReplays = await db.Services.CountAsync(x=>x.IsPublished && x.RecordingCheckStatus=="dead");
  return View(await db.Services.AsNoTracking().Include(x=>x.Speaker).OrderByDescending(x=>x.StartsAtUtc).ToListAsync());
 }
 // One-click live: sets the start time to now when the service was scheduled for later, ends any other live service, alerts subscribers.
 [HttpPost] public async Task<IActionResult> GoLiveNow(int id)
 {
  var item=await db.Services.FindAsync(id); if(item is null)return NotFound();
  var nowUtc=DateTime.UtcNow;
  if(item.StartsAtUtc<nowUtc.AddHours(-5)){TempData["Notice"]="That service is in the past. Add a new service for today, then go live.";return RedirectToAction(nameof(Index));}
  var wasLive=item.IsLive && item.StartsAtUtc<=nowUtc;
  await using var transaction=await db.Database.BeginTransactionAsync();
  await db.Services.Where(x=>x.IsLive && x.Id!=id).ExecuteUpdateAsync(update=>update.SetProperty(x=>x.IsLive,false));
  item.IsPublished=true; item.IsLive=true; if(item.StartsAtUtc>nowUtc)item.StartsAtUtc=nowUtc;
  try { await db.SaveChangesAsync(); await transaction.CommitAsync(); }
  catch(DbUpdateException) { TempData["Notice"]="Could not go live. Reload the page and try again."; return RedirectToAction(nameof(Index)); }
  if(!wasLive) await pushNotifications.NotifyLiveAsync(item.Title);
  TempData["Notice"]="You are live. Visitors now see the live service."; return RedirectToAction(nameof(Index));
 }
 [HttpPost] public async Task<IActionResult> EndLive(int id)
 {
  var item=await db.Services.FindAsync(id); if(item is null)return NotFound();
  item.IsLive=false;
  // A service that was streamed stays watchable: its broadcast link becomes the recording shown under Messages,
  // so the archive picks it up without a second trip to the editor. Anything already set is left alone.
  var adoptedRecording=false;
  if(string.IsNullOrWhiteSpace(item.VideoRecordingUrl)) { var broadcast=item.FacebookLiveUrl ?? item.YouTubeLiveUrl; if(!string.IsNullOrWhiteSpace(broadcast)) { item.VideoRecordingUrl=broadcast; adoptedRecording=true; } }
  if(string.IsNullOrWhiteSpace(item.AudioRecordingUrl) && !string.IsNullOrWhiteSpace(item.LiveAudioUrl)) { item.AudioRecordingUrl=item.LiveAudioUrl; adoptedRecording=true; }
  await db.SaveChangesAsync();
  TempData["Notice"]=adoptedRecording ? "Live broadcast ended. The service is now in the message archive with this broadcast as its recording." : "Live broadcast ended."; return RedirectToAction(nameof(Index));
 }
 public async Task<IActionResult> Create() { await Lists(); return View("Edit", new Service { StartsAtUtc = DateTime.UtcNow }); }
 [HttpGet] public async Task<IActionResult> Edit(int id) { var item=await db.Services.FindAsync(id); if(item is null)return NotFound(); await Lists(); return View(item); }
 [HttpPost, RequestSizeLimit(RecordingAudioStore.UploadLimitBytes), RequestFormLimits(MultipartBodyLengthLimit = RecordingAudioStore.MaxBytes)] public Task<IActionResult> Create([FromForm(Name="StartsAtWat")] DateTime? startsAtWat, IFormFile? audioFile,[Bind("Title,Description,AudioOnly,MessageDraft,Transcript,Scripture,StartsAtUtc,SpeakerId,SeriesId,IsPublished,IsLive,FacebookLiveUrl,YouTubeLiveUrl,LiveAudioUrl,VideoRecordingUrl,FacebookRecordingUrl,YouTubeRecordingUrl,AudioRecordingUrl,ThumbnailUrl")] Service input) { input.StartsAtUtc=startsAtWat.HasValue?DateTime.SpecifyKind(startsAtWat.Value.AddHours(-1),DateTimeKind.Utc):default; return Save(input,null,audioFile); }
 [HttpPost, RequestSizeLimit(RecordingAudioStore.UploadLimitBytes), RequestFormLimits(MultipartBodyLengthLimit = RecordingAudioStore.MaxBytes)] public Task<IActionResult> Edit(int id,[FromForm(Name="StartsAtWat")] DateTime? startsAtWat, IFormFile? audioFile,[Bind("Title,Description,AudioOnly,MessageDraft,Transcript,Scripture,StartsAtUtc,SpeakerId,SeriesId,IsPublished,IsLive,FacebookLiveUrl,YouTubeLiveUrl,LiveAudioUrl,VideoRecordingUrl,FacebookRecordingUrl,YouTubeRecordingUrl,AudioRecordingUrl,ThumbnailUrl,RowVersion")] Service input) { input.StartsAtUtc=startsAtWat.HasValue?DateTime.SpecifyKind(startsAtWat.Value.AddHours(-1),DateTimeKind.Utc):default; return Save(input,id,audioFile); }
 private async Task<IActionResult> Save(Service input,int? id, IFormFile? audioFile)
 {
  input.Id=id??0;
  // Checked before the file is written, so a rejected upload never leaves a stray file behind.
  if (audioFile is { Length: > 0 })
  {
   if (!sermonAudio.IsSupported(audioFile)) ModelState.AddModelError("audioFile","Choose an MP3 file.");
   else if (audioFile.Length > RecordingAudioStore.MaxBytes) ModelState.AddModelError("audioFile","That recording is larger than 100 MB. Export it at a lower bitrate.");
  }
  var nowUtc = DateTime.UtcNow;
  var wasLive = id.HasValue && await db.Services.AsNoTracking().AnyAsync(x=>x.Id==id.Value && x.IsLive && x.StartsAtUtc<=nowUtc && x.StartsAtUtc>=nowUtc.AddHours(-5));
  if(input.StartsAtUtc==default)ModelState.AddModelError("StartsAtUtc","Choose the service date and time.");
  if(input.IsLive && !input.IsPublished)ModelState.AddModelError("IsLive","Publish the service before marking it live.");
  if(input.IsLive && await db.Services.AnyAsync(x=>x.IsLive && x.IsPublished && x.StartsAtUtc<=nowUtc && x.StartsAtUtc>=nowUtc.AddHours(-5) && x.Id!=input.Id))ModelState.AddModelError("IsLive","Another service is live. End that service first.");
  if(input.SpeakerId.HasValue && !await db.Speakers.AnyAsync(x=>x.Id==input.SpeakerId))ModelState.AddModelError("SpeakerId","Choose an existing speaker.");
  if(input.SeriesId.HasValue && !await db.Series.AnyAsync(x=>x.Id==input.SeriesId))ModelState.AddModelError("SeriesId","Choose an existing series.");
  if(ModelState.IsValid)
  {
   // An uploaded file replaces whatever audio URL the form carried and becomes the recording's audio source.
   string? uploadedAudio = null, replacedAudio = null;
   if (audioFile is { Length: > 0 })
   {
    if(id.HasValue) replacedAudio = await db.Services.AsNoTracking().Where(x=>x.Id==id.Value).Select(x=>x.AudioRecordingUrl).FirstOrDefaultAsync();
    uploadedAudio = await sermonAudio.SaveAsync(audioFile, input.Title, HttpContext.RequestAborted);
    input.AudioRecordingUrl = uploadedAudio;
   }
   if (input.IsLive)
    await db.Services.Where(x=>x.IsLive && x.Id!=input.Id && (!x.IsPublished || x.StartsAtUtc>nowUtc || x.StartsAtUtc<nowUtc.AddHours(-5)))
     .ExecuteUpdateAsync(update=>update.SetProperty(x=>x.IsLive,false));
   if(id.HasValue)
   {
    var existing=await db.Services.FindAsync(id.Value); if(existing is null)return NotFound();
    // A different link needs a fresh test: keeping the old "working" badge would hide a broken replacement.
    if(existing.FacebookRecordingUrl!=input.FacebookRecordingUrl || existing.YouTubeRecordingUrl!=input.YouTubeRecordingUrl || existing.VideoRecordingUrl!=input.VideoRecordingUrl)
    { input.RecordingCheckedAtUtc=null; input.RecordingCheckStatus=null; input.RecordingCheckNote=null; }
    else { input.RecordingCheckedAtUtc=existing.RecordingCheckedAtUtc; input.RecordingCheckStatus=existing.RecordingCheckStatus; input.RecordingCheckNote=existing.RecordingCheckNote; }
    db.Entry(existing).CurrentValues.SetValues(input);
    db.Entry(existing).Property(x=>x.RowVersion).OriginalValue=input.RowVersion;
   }
   else db.Services.Add(input);
   try
   {
    await db.SaveChangesAsync();
    // Only now is the previous recording unreferenced; an external URL is never touched by Delete.
    if (uploadedAudio is not null) await sermonAudio.DeleteAsync(replacedAudio);
    if (input.IsLive && !wasLive) await pushNotifications.NotifyLiveAsync(input.Title);
    TempData["Notice"]=uploadedAudio is null ? "Service saved." : "Service saved. The uploaded audio is now this message's recording."; return RedirectToAction(nameof(Index));
   }
   catch(DbUpdateConcurrencyException) { await sermonAudio.DeleteAsync(uploadedAudio); ModelState.AddModelError("","This service changed in another session. Reload the page before saving again."); }
   catch(DbUpdateException) { await sermonAudio.DeleteAsync(uploadedAudio); ModelState.AddModelError("","Unable to save. Check whether another service was marked live, then retry."); }
   // The visitor closed the page mid-save: drop the file instead of leaving one the database never points at.
   catch(OperationCanceledException) { await sermonAudio.DeleteAsync(uploadedAudio); throw; }
  }
  await Lists(); return View("Edit",input);
 }
 private async Task Lists() { ViewBag.Speakers=new SelectList(await db.Speakers.OrderBy(x=>x.Name).ToListAsync(),"Id","Name"); ViewBag.Series=new SelectList(await db.Series.OrderBy(x=>x.Title).ToListAsync(),"Id","Title"); }
}

