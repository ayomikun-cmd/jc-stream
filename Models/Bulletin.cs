using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

public sealed class WeeklyBulletin
{
    public int Id { get; set; }
    [Required, StringLength(160)] public string Title { get; set; } = "";
    [Required, StringLength(240)] public string FileName { get; set; } = "";
    public DateTime IssueDateUtc { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public bool IsPublished { get; set; }
}

public sealed class BulletinSubscriber
{
    [StringLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
}

public sealed class BulletinSubscribeInput
{
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = "";
    public string? Website { get; set; }
}
