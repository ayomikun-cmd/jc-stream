using CovenantMedia.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Controllers;
public class ServicesController(MediaDbContext db) : Controller
{
 public async Task<IActionResult> Index(string? q, int? speakerId, int? seriesId, int page=1)
 {
  page=Math.Max(1,page);
  var query=db.Services.AsNoTracking().Include(x=>x.Speaker).Include(x=>x.Series).Where(x=>x.IsPublished && !x.IsLive);
  ViewBag.TotalPublishedCount=await db.Services.AsNoTracking().CountAsync(x=>x.IsPublished && !x.IsLive);
  if (!string.IsNullOrWhiteSpace(q)) query=query.Where(x=>x.Title.Contains(q) || (x.Description != null && x.Description.Contains(q)));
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
  return item is null ? NotFound() : View(item);
 }
}

