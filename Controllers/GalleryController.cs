using CovenantMedia.Services;
using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
namespace CovenantMedia.Controllers;
public class GalleryController(MediaDbContext db, GalleryStore store) : Controller
{
 private const string ChurchAlbumId = "our-church";
 // The seed album is unpublished; the public "our-church" URL belongs to the imported album.
 private const string ChurchAlbumSlug = "our-church-seed";
 private static readonly (string Id, string File, string Caption, string Alt)[] ChurchPhotos =
 [
  ("church-entrance", "church-entrance-2026.jpg", "The entrance to Jesus Covenant.", "The entrance gate and church sign at RCCG Jesus Covenant."),
  ("church-sign", "church-sign-2026.jpg", "The Jesus Covenant sign.", "A close view of the Redeemed Christian Church of God Jesus Covenant sign."),
  ("church-building", "church-building-2026.jpg", "The church building.", "The exterior of the RCCG Jesus Covenant church building in Bodija."),
  ("church-sign-services", "church-sign-services-2026.jpg", "Our church and weekly services.", "The church sign and weekly service board outside Jesus Covenant."),
  ("church-side", "church-side-2026.jpg", "The church grounds.", "A side view of the church building and grounds."),
  ("church-entrance-arrival", "church-entrance-arrival-2026.jpg", "Welcome to Jesus Covenant.", "The church entrance with visitors arriving."),
  ("church-grounds", "church-grounds-2026.jpg", "The church building and grounds.", "A wide view of the church building and grounds."),
  ("church-main-gate", "church-main-gate-2026.jpg", "The main church entrance.", "The main entrance to RCCG Jesus Covenant."),
 ];

 private static GalleryAlbum ChurchAlbum() => new()
 {
  Id = ChurchAlbumId,
  Title = "Our Church",
  Slug = ChurchAlbumSlug,
  Description = "A look around RCCG Jesus Covenant, The Hall of Miracles, in Bodija, Ibadan—from the entrance and church signage to the building and grounds.",
  CoverPhotoId = "church-building",
  // Stored as UTC like every other album date (local 12 October 2026, 1 hour behind UTC); Postgres rejects
  // a timestamp that does not state its zone.
  Date = new DateTime(2026, 10, 11, 23, 0, 0, DateTimeKind.Utc),
  Published = true,
  Photos = ChurchPhotos.Select((photo, index) => new GalleryPhoto
  {
   Id = photo.Id,
   AlbumId = ChurchAlbumId,
   File = photo.File,
   Caption = photo.Caption,
   AltText = photo.Alt,
   Seed = true,
   SortOrder = index
  }).ToList()
 };

 public async Task<IActionResult> Index()
 {
  if (!await db.GalleryAlbums.AnyAsync(album => album.Id == ChurchAlbumId))
  {
   db.GalleryAlbums.Add(ChurchAlbum());
   await db.SaveChangesAsync();
  }
  // Remove confirmed duplicate seed photos from the existing church album. This is idempotent.
  var duplicatePhotoIds = new[] { "church-services-sign", "church-gate-arrival", "church-front" };
  var duplicateSeedPhotos = await db.GalleryPhotos
   .Where(photo => photo.AlbumId == ChurchAlbumId && photo.Seed && duplicatePhotoIds.Contains(photo.Id))
   .ToListAsync();
  if (duplicateSeedPhotos.Count > 0)
  {
   db.GalleryPhotos.RemoveRange(duplicateSeedPhotos);
   await db.SaveChangesAsync();
  }
  var albums=await db.GalleryAlbums.AsNoTracking().Include(x=>x.Photos).Where(x=>x.Published && x.Photos.Any()).OrderByDescending(x=>x.Date).ToListAsync();
  var cards=albums.Select(album=>new GalleryAlbumCard
  {
   Slug=album.Slug, Title=album.Title, Description=album.Description, Date=album.Date,
   PhotoCount=album.Photos.Count,
   CoverPhotoId=album.Photos.FirstOrDefault(photo=>photo.Id==album.CoverPhotoId)?.Id ?? album.Photos.OrderBy(photo=>photo.SortOrder).ThenBy(photo=>photo.Id).First().Id
  }).ToList();
  return View(cards);
 }

 [HttpGet("/Gallery/Album/{slug}")]
 public async Task<IActionResult> Album(string slug)
 {
  var album=await db.GalleryAlbums.AsNoTracking().Include(x=>x.Photos.OrderBy(photo=>photo.SortOrder).ThenBy(photo=>photo.Id)).SingleOrDefaultAsync(x=>x.Slug==slug && x.Published);
  if(album is null || album.Photos.Count==0)return NotFound();
  return View(album);
 }

 public async Task<IActionResult> Photo(string id)
 {
  var photo=await db.GalleryPhotos.AsNoTracking().Include(x=>x.Album).SingleOrDefaultAsync(x=>x.Id==id);
  if(photo is null || photo.Album is null || (!photo.Album.Published && User.Identity?.IsAuthenticated!=true))return NotFound();
  var path=store.PhotoPath(photo);
  if(!System.IO.File.Exists(path))return NotFound();
  Response.Headers["X-Content-Type-Options"]="nosniff";
  Response.Headers.CacheControl=photo.Album.Published?"public, max-age=86400":"private, no-store";
  var extension=Path.GetExtension(path).ToLowerInvariant();
  var contentType = extension switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
  return PhysicalFile(path,contentType);
 }
}

