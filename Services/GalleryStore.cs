using CovenantMedia.Models;
using System.Text.Json;
namespace CovenantMedia.Services;

/// <summary>
/// Gallery photo files. Uploaded photos live in the media store (Vercel Blob in production, App_Data/Gallery
/// locally); the photos that ship with the site stay in wwwroot/images. The legacy albums.json catalog is only
/// read once, on the first start after the move to Postgres, so it is kept as it was.
/// </summary>
public class GalleryStore(IWebHostEnvironment environment, IConfiguration configuration, IMediaStorage storage)
{
 private readonly SemaphoreSlim gate = new(1,1);
 public string DirectoryPath => configuration["Gallery:StoragePath"] ?? Path.Combine(environment.ContentRootPath,"App_Data","Gallery");
 private string Catalog => Path.Combine(DirectoryPath,"albums.json");

 private List<GalleryAlbum> Read()
 {
  if (!File.Exists(Catalog)) return [new GalleryAlbum { Id="church-family", Title="Our church family", Published=true, Photos=new[]{"worship.jpg","congregation-wide.png","congregation-joy.png","church-altar.png","church-thanksgiving.png","congregation-fellowship.png"}.Select(file=>new GalleryPhoto{Id=Path.GetFileNameWithoutExtension(file), File=file,Seed=true,Caption=SeedCaption(file),AltText=SeedAltText(file)}).ToList() }];
  var albums = JsonSerializer.Deserialize<List<GalleryAlbum>>(File.ReadAllText(Catalog)) ?? [];
  foreach (var photo in albums.SelectMany(album => album.Photos).Where(photo => photo.Seed))
  {
   var oldCaption = LegacyCaption(photo.File);
   if (oldCaption is not null && (photo.Caption == oldCaption || photo.Caption == "Worship and fellowship at Jesus Covenant")) photo.Caption = SeedCaption(photo.File);
   if (oldCaption is not null && (string.IsNullOrWhiteSpace(photo.AltText) || photo.AltText == oldCaption || photo.AltText == "Worship and fellowship at Jesus Covenant")) photo.AltText = SeedAltText(photo.File);
  }
  return albums;
 }
 private static string? LegacyCaption(string file) => Path.GetFileName(file).ToLowerInvariant() switch
 {
  "worship.jpg" => "The congregation gathers for worship at Jesus Covenant",
  "congregation-wide.png" => "Church members seated together during a service",
  "congregation-joy.png" => "Members celebrate together during worship",
  "church-altar.png" => "A moment of prayer and worship at the altar",
  "church-thanksgiving.png" => "The church family celebrates a thanksgiving service",
  "congregation-fellowship.png" => "Members sharing fellowship after worship",
  _ => null
 };
 private static string SeedCaption(string file) => Path.GetFileName(file).ToLowerInvariant() switch
 {
  "worship.jpg" => "The church congregation gathers for worship at Jesus Covenant.",
  "congregation-wide.png" => "A wide view of the congregation seated together during a church service.",
  "congregation-joy.png" => "Church members smile and celebrate together during worship.",
  "church-altar.png" => "Members worship and pray together near the church altar.",
  "church-thanksgiving.png" => "The church family gathers to give thanks during a thanksgiving service.",
  "congregation-fellowship.png" => "Members spend time together in fellowship after worship.",
  _ => "Church family at RCCG Jesus Covenant"
 };
 private static string SeedAltText(string file) => Path.GetFileName(file).ToLowerInvariant() switch
 {
  "worship.jpg" => "Congregation standing together in worship inside the church.",
  "congregation-wide.png" => "Rows of church members gathered for a service in the sanctuary.",
  "congregation-joy.png" => "Members of the congregation smiling during a joyful moment of worship.",
  "church-altar.png" => "People gathered in prayer and worship at the altar.",
  "church-thanksgiving.png" => "Church members celebrating and giving thanks together.",
  "congregation-fellowship.png" => "Church members talking together during fellowship.",
  _ => "A moment from church life at RCCG Jesus Covenant."
 };
 public async Task<List<GalleryAlbum>> All()
 {
  await gate.WaitAsync(); try{return Read();}finally{gate.Release();}
 }
 public async Task Change(Action<List<GalleryAlbum>> update)
 {
  await gate.WaitAsync();
  try { Directory.CreateDirectory(DirectoryPath);var albums=Read();update(albums);var temp=Catalog+".tmp";await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(albums));File.Move(temp,Catalog,true); }
  finally{gate.Release();}
 }

 /// <summary>Where an uploaded photo is stored; seed photos are never stored, they ship with the site.</summary>
 public string KeyFor(GalleryPhoto photo) => MediaKeys.Gallery + Path.GetFileName(photo.File);

 /// <summary>The photo's bytes and content type: seed photos from wwwroot/images, everything else from the store.</summary>
 public async Task<(Stream Stream, string ContentType)?> OpenPhotoAsync(GalleryPhoto photo, CancellationToken token = default)
 {
  var file = Path.GetFileName(photo.File);
  if (photo.Seed)
  {
   var optimized = Path.Combine(environment.WebRootPath, "images", Path.GetFileNameWithoutExtension(file) + ".webp");
   var path = File.Exists(optimized) ? optimized : Path.Combine(environment.WebRootPath, "images", file);
   if (!File.Exists(path)) return null;
   return (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous),MediaKeys.ContentType(path));
  }
  var stream = await storage.OpenAsync(KeyFor(photo), token);
  return stream is null ? null : (stream, MediaKeys.ContentType(file));
 }

 public Task SavePhotoAsync(GalleryPhoto photo, byte[] bytes, CancellationToken token = default) =>
  storage.PutAsync(KeyFor(photo), bytes, MediaKeys.ContentType(photo.File), token);

 public async Task<byte[]?> ReadPhotoAsync(GalleryPhoto photo, CancellationToken token = default)
 {
  await using var stream = await storage.OpenAsync(KeyFor(photo), token);
  if (stream is null) return null;
  using var buffer = new MemoryStream();
  await stream.CopyToAsync(buffer, token);
  return buffer.ToArray();
 }

 public async Task<bool> PhotoExistsAsync(GalleryPhoto photo, CancellationToken token = default) =>
  photo.Seed ? await Task.FromResult(true) : await storage.ExistsAsync(KeyFor(photo), token);

 public Task DeletePhotoAsync(GalleryPhoto photo, CancellationToken token = default) =>
  photo.Seed ? Task.CompletedTask : storage.DeleteAsync(KeyFor(photo), token);

 /// <summary>Every uploaded photo file name in the store, for recovery and backups.</summary>
 public Task<IReadOnlyList<string>> StoredPhotoFilesAsync(CancellationToken token = default) => storage.ListAsync(MediaKeys.Gallery, token);
}
