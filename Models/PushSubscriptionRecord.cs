using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

/// <summary>One browser's opt-in endpoint for background live-service alerts.</summary>
public sealed class PushSubscriptionRecord
{
 public int Id { get; set; }
 [Required, StringLength(2048)] public string Endpoint { get; set; } = "";
 [Required, StringLength(64)] public string EndpointHash { get; set; } = "";
 [Required, StringLength(256)] public string P256dh { get; set; } = "";
 [Required, StringLength(256)] public string Auth { get; set; } = "";
 public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
 public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
