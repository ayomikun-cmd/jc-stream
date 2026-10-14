using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Data;

public static class ContentBackup
{
 public sealed record Snapshot(int Version, DateTime CreatedUtc, List<Speaker> Speakers, List<Series> Series, List<Service> Services);
 public static async Task ExportAsync(MediaDbContext db, string path)
 {
  var data = new Snapshot(1, DateTime.UtcNow, await db.Speakers.AsNoTracking().ToListAsync(),
   await db.Series.AsNoTracking().ToListAsync(), await db.Services.AsNoTracking().ToListAsync());
  // Never overwrite an existing backup. This file includes private drafts/transcripts.
  await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
  await JsonSerializer.SerializeAsync(file, data);
 }
 public static async Task ImportAsync(MediaDbContext db, string path)
 {
  await using var file = File.OpenRead(path);
  var data = await JsonSerializer.DeserializeAsync<Snapshot>(file) ?? throw new InvalidDataException("Empty backup.");
  if(data.Version != 1) throw new InvalidDataException("Unsupported backup version.");
  foreach(var entity in data.Speakers.Cast<object>().Concat(data.Series).Concat(data.Services))
   Validator.ValidateObject(entity, new ValidationContext(entity), true);
  if(data.Speakers.Select(x=>x.Id).Distinct().Count()!=data.Speakers.Count ||
     data.Series.Select(x=>x.Id).Distinct().Count()!=data.Series.Count ||
     data.Services.Select(x=>x.Id).Distinct().Count()!=data.Services.Count || data.Services.Count(x=>x.IsLive)>1)
   throw new InvalidDataException("Invalid identities or live service state.");
  if(data.Services.Any(x=>x.SpeakerId.HasValue&&!data.Speakers.Any(s=>s.Id==x.SpeakerId) ||
                           x.SeriesId.HasValue&&!data.Series.Any(s=>s.Id==x.SeriesId)))
   throw new InvalidDataException("Missing speaker or series.");
  await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
  // A second run refuses to duplicate or replace hosted content.
  if(await db.Services.AnyAsync() || await db.Speakers.AnyAsync() || await db.Series.AnyAsync())
   throw new InvalidOperationException("Destination already contains content. Nothing imported.");
  var speakers = new Dictionary<int, Speaker>(); var series = new Dictionary<int, Series>();
  foreach(var item in data.Speakers) { var oldId=item.Id; item.Id=0; item.Services=[]; speakers.Add(oldId,item); db.Speakers.Add(item); }
  foreach(var item in data.Series) { var oldId=item.Id; item.Id=0; item.Services=[]; series.Add(oldId,item); db.Series.Add(item); }
  await db.SaveChangesAsync();
  foreach(var item in data.Services)
  {
   item.Id=0; item.RowVersion=[]; item.Speaker=null; item.Series=null;
   item.SpeakerId=item.SpeakerId.HasValue?speakers[item.SpeakerId.Value].Id:null;
   item.SeriesId=item.SeriesId.HasValue?series[item.SeriesId.Value].Id:null;
   db.Services.Add(item);
  }
  await db.SaveChangesAsync(); await transaction.CommitAsync();
 }
}
