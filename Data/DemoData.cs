using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;
namespace CovenantMedia.Data;
public static class DemoData
{
 public static async Task SeedAsync(MediaDbContext db)
 {
  if (await db.Services.AnyAsync()) return;
  var speaker = new Speaker { Name = "Guest Minister", Biography = "Sample speaker — update before publishing." };
  var series = new Series { Title = "Walking in Faith", Description = "Sample series for your first look around." };
  db.Services.AddRange(
   new Service { Title = "A faith that carries us", Description = "Sample service. Add a recording to make this message available for replay.", Scripture = "Hebrews 11:1", StartsAtUtc = new DateTime(2026,9,20,8,0,0,DateTimeKind.Utc), Speaker=speaker, Series=series, IsPublished=false },
   new Service { Title = "Grace for the journey", Description = "Sample service. Replace this entry with a message from your church.", Scripture = "2 Corinthians 12:9", StartsAtUtc = new DateTime(2026,9,13,8,0,0,DateTimeKind.Utc), Speaker=speaker, Series=series, IsPublished=false },
   new Service { Title = "Rooted in His love", Description = "Sample service. Video and audio will appear here once connected.", Scripture = "Ephesians 3:17", StartsAtUtc = new DateTime(2026,9,6,8,0,0,DateTimeKind.Utc), Speaker=speaker, Series=series, IsPublished=false });
  await db.SaveChangesAsync();
 }
}


