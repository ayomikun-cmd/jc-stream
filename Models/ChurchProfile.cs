using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

public sealed class PastorProfile
{
    public int Id { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, StringLength(180)] public string Role { get; set; } = "";
    [StringLength(3000)] public string Biography { get; set; } = "";
    [ThumbnailReference, StringLength(2048)] public string? PhotoUrl { get; set; }
}

public sealed class MinistryGroup
{
    public int Id { get; set; }
    [Required, StringLength(140)] public string Name { get; set; } = "";
    [Required, StringLength(1200)] public string Description { get; set; } = "";
    [StringLength(160)] public string? MeetingInfo { get; set; }
    [HttpsUrl, StringLength(2048)] public string? MoreInfoUrl { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsPublished { get; set; }
}
