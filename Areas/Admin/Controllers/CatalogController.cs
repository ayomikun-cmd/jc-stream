using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Areas.Admin.Controllers;
[Area("Admin"),Authorize]
public class CatalogController(MediaDbContext db):Controller
{
 public async Task<IActionResult> Index() { ViewBag.Series=await db.Series.OrderBy(x=>x.Title).ToListAsync(); return View(await db.Speakers.OrderBy(x=>x.Name).ToListAsync()); }
 [HttpPost] public async Task<IActionResult> Speaker([Bind("Name,Biography")] Speaker item) { if(!ModelState.IsValid){TempData["Notice"]="Enter a speaker name (up to 120 characters).";return RedirectToAction("Index");} db.Speakers.Add(item);await db.SaveChangesAsync();return RedirectToAction("Index"); }
 [HttpPost] public async Task<IActionResult> Series([Bind("Title,Description")] Series item) { if(!ModelState.IsValid){TempData["Notice"]="Enter a series title (up to 160 characters).";return RedirectToAction("Index");} db.Series.Add(item);await db.SaveChangesAsync();return RedirectToAction("Index"); }
}

