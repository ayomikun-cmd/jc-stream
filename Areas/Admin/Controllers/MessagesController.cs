using CovenantMedia.Data;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Areas.Admin.Controllers;
[Area("Admin"), Authorize]
public class MessagesController(MediaDbContext db, MessageAssistant assistant) : Controller
{
 private static readonly System.Collections.Concurrent.ConcurrentDictionary<int,SemaphoreSlim> Processing = new();
 [HttpPost, RequestSizeLimit(27000000), RequestFormLimits(MultipartBodyLengthLimit=27000000)]
 public async Task<IActionResult> Generate(int id, IFormFile? recording, bool consent, CancellationToken token)
 {
  var item = await db.Services.FindAsync([id], token);
  if(item is null) return NotFound();
  string? problem = null;
  if(!assistant.Configured) problem="The message assistant needs an OpenAI API key configured on the server.";
  else if(!consent) problem="Confirm that this recording or transcript may be sent for paid AI processing.";
  else if(!string.IsNullOrWhiteSpace(item.MessageDraft)) problem="A private draft already exists. Review or clear it and save before generating another.";
  else if(recording is not null && (recording.Length==0 || recording.Length>25000000 || !new[]{".mp3",".mp4",".m4a",".wav",".webm",".mpeg",".mpga"}.Contains(Path.GetExtension(recording.FileName).ToLowerInvariant()))) problem="Choose an MP3, MP4, M4A, WAV, WEBM, MPEG or MPGA recording under 25 MB.";
  else if(recording is null && string.IsNullOrWhiteSpace(item.Transcript)) problem="Upload a recording or save a transcript first.";
  if(problem is not null) { TempData["Notice"]=problem; return RedirectToAction("Edit","Services",new{id}); }
  var gate = Processing.GetOrAdd(id,_=>new SemaphoreSlim(1,1));
  if(!await gate.WaitAsync(0,token)){TempData["Notice"]="This service is already being processed. Wait before trying again.";return RedirectToAction("Edit","Services",new{id});}
  try
  {
   await db.Entry(item).ReloadAsync(token);
   if(!string.IsNullOrWhiteSpace(item.MessageDraft)){TempData["Notice"]="A draft already exists. Reload to review it.";return RedirectToAction("Edit","Services",new{id});}
   if(recording is not null)
   {
    item.Transcript=await assistant.Transcribe(recording,token);
    await db.SaveChangesAsync(token); // Keep the transcript even if drafting subsequently fails.
   }
   item.MessageDraft=await assistant.Draft(item.Transcript!,token);
   await db.SaveChangesAsync(token);
   TempData["Notice"]="Private draft saved. Review the English/Yoruba transcript and draft before publishing.";
  }
  catch(DbUpdateConcurrencyException){TempData["Notice"]="The service changed during processing. Reload before trying again.";}
  catch(Exception ex) when(ex is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or OperationCanceledException)
  { TempData["Notice"]="Processing did not complete. Any saved transcript is retained. Check the provider account and reload before retrying; do not resubmit repeatedly."; }
  finally {gate.Release();}
  return RedirectToAction("Edit","Services",new{id});
 }
}
