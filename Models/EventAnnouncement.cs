using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

public sealed class EventAnnouncement
{
    public int Id { get; set; }
    [Required, StringLength(160)] public string Title { get; set; } = "";
    [Required, StringLength(320)] public string Summary { get; set; } = "";
    [StringLength(4000)] public string? Details { get; set; }
    [Required, StringLength(180)] public string Location { get; set; } = "RCCG Jesus Covenant, Bodija, Ibadan";
    [HttpsUrl, StringLength(2048)] public string? MoreInfoUrl { get; set; }
    [StringLength(240)] public string? ImagePath { get; set; }
    [StringLength(240)] public string? ImageAltText { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
