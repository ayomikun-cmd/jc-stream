using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Controllers;
// The archive's series pages: the list of series, and one series with its messages.
public sealed record SeriesSummary(int Id, string Title, string? Description, int Count, DateTime? LatestUtc);
public sealed record SeriesPage(Series Series, List<Service> Messages);
public class ServicesController(MediaDbContext db) : Controller
{
 public async Task<IActionResult> Index(string? q, int? speakerId, int? seriesId, int page=1)
 {
  page=Math.Max(1,page);
  var query=db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series).Where(x=>x.IsPublished && !x.IsLive);
  ViewBag.TotalPublishedCount=await db.Services.AsNoTracking().CountAsync(x=>x.IsPublished && !x.IsLive);
  // Title, description and transcript: a member who remembers a phrase can find the message.
  if (!string.IsNullOrWhiteSpace(q))
  {
   var term=q.Trim();
   query=query.Where(x=>x.Title.Contains(term) || (x.Description != null && x.Description.Contains(term)) || (x.Transcript != null && x.Transcript.Contains(term)));
  }
  if(speakerId.HasValue) query=query.Where(x=>x.SpeakerId==speakerId);
  if(seriesId.HasValue) query=query.Where(x=>x.SeriesId==seriesId);
  var count=await query.CountAsync(); ViewBag.PublishedCount=count; page=Math.Min(page, Math.Max(1,(int)Math.Ceiling(count/9d)));
  ViewBag.Page=page; ViewBag.Pages=(int)Math.Ceiling(count/9d); ViewBag.Query=q;
  ViewBag.Speakers=new Microsoft.AspNetCore.Mvc.Rendering.SelectList(await db.Speakers.Where(s=>s.Services.Any(x=>x.IsPublished && !x.IsLive)).OrderBy(x=>x.Name).ToListAsync(),"Id","Name",speakerId);
  ViewBag.Series=new Microsoft.AspNetCore.Mvc.Rendering.SelectList(await db.Series.Where(s=>s.Services.Any(x=>x.IsPublished && !x.IsLive)).OrderBy(x=>x.Title).ToListAsync(),"Id","Title",seriesId);
  ViewBag.SpeakerId=speakerId; ViewBag.SeriesId=seriesId;
  ViewBag.ShortMessages=await db.PastoralMessages.AsNoTracking().Where(x=>x.IsPublished).OrderByDescending(x=>x.PostedAtUtc).ToListAsync();
  // The newest published service drives the "latest service" preview at the top of the page.
  ViewBag.Featured=await db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series).Where(x=>x.IsPublished && !x.IsLive).OrderByDescending(x=>x.StartsAtUtc).ThenByDescending(x=>x.Id).FirstOrDefaultAsync();
  return View(await query.OrderByDescending(x=>x.StartsAtUtc).ThenByDescending(x=>x.Id).Skip((page-1)*9).Take(9).ToListAsync());
 }
 public async Task<IActionResult> Details(int id)
 {
  var item=await db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series).SingleOrDefaultAsync(x=>x.Id==id && x.IsPublished);
  if (item is null) return NotFound();
  // Neighbours in date order, so the archive can be read straight through instead of going back to the list.
  ViewBag.Previous=await db.Services.AsNoTracking()
   .Where(x=>x.IsPublished && !x.IsLive && (x.StartsAtUtc<item.StartsAtUtc || (x.StartsAtUtc==item.StartsAtUtc && x.Id<item.Id)))
   .OrderByDescending(x=>x.StartsAtUtc).ThenByDescending(x=>x.Id).Select(x=>new { x.Id, x.Title }).FirstOrDefaultAsync();
  ViewBag.Next=await db.Services.AsNoTracking()
   .Where(x=>x.IsPublished && !x.IsLive && (x.StartsAtUtc>item.StartsAtUtc || (x.StartsAtUtc==item.StartsAtUtc && x.Id>item.Id)))
   .OrderBy(x=>x.StartsAtUtc).ThenBy(x=>x.Id).Select(x=>new { x.Id, x.Title }).FirstOrDefaultAsync();
  return View(item);
 }
 // /Services/Series          → every series with messages
 // /Services/Series/5        → one series and its messages
 public async Task<IActionResult> Series(int? id)
 {
  if (id is null)
  {
   // Filter and order before the projection: a record built in SQL cannot be filtered on its own Count.
   var series=await db.Series.AsNoTracking()
    .Where(s=>s.Services.Any(x=>x.IsPublished && !x.IsLive))
    .Select(s=>new SeriesSummary(s.Id,s.Title,s.Description,
     s.Services.Count(x=>x.IsPublished && !x.IsLive),
     s.Services.Where(x=>x.IsPublished && !x.IsLive).Max(x=>(DateTime?)x.StartsAtUtc)))
    .ToListAsync();
   return View(series.OrderByDescending(x=>x.LatestUtc).ThenBy(x=>x.Title).ToList());
  }
  var current=await db.Series.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id.Value);
  if (current is null) return NotFound();
  var messages=await db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series)
   .Where(x=>x.SeriesId==id.Value && x.IsPublished && !x.IsLive)
   .OrderByDescending(x=>x.StartsAtUtc).ThenByDescending(x=>x.Id).ToListAsync();
  return View("SeriesDetail",new SeriesPage(current,messages));
 }
}
