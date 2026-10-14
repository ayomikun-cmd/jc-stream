using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

public enum VisitorRequestStatus { New, Contacted, Closed }

/// <summary>Private request sent through the public welcome, prayer or care form.</summary>
public sealed class VisitorRequest
{
    [StringLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [StringLength(80)] public string Name { get; set; } = "";
    [StringLength(20)] public string Phone { get; set; } = "";
    [StringLength(120)] public string? Email { get; set; }
    [StringLength(1000)] public string? Message { get; set; }
    public bool IsFirstTime { get; set; }
    public bool GaveLifeToChrist { get; set; }
    public bool WantsToJoin { get; set; }
    public bool HasPrayerRequest { get; set; }
    public bool WantsCounselling { get; set; }
    public bool NeedsWelfareSupport { get; set; }
    public bool WantsMembershipInformation { get; set; }
    public VisitorRequestStatus Status { get; set; } = VisitorRequestStatus.New;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Public input is intentionally separate from the private stored record.</summary>
public sealed class NewHereInput
{
    public bool IsFirstTime { get; set; }
    public bool GaveLifeToChrist { get; set; }
    public bool WantsToJoin { get; set; }
    public bool HasPrayerRequest { get; set; }
    public bool WantsCounselling { get; set; }
    public bool NeedsWelfareSupport { get; set; }
    public bool WantsMembershipInformation { get; set; }

    [Required(ErrorMessage = "Please enter your name."), StringLength(80)]
    public string Name { get; set; } = "";
    [Required(ErrorMessage = "Please enter a phone number."), StringLength(20)]
    [RegularExpression(@"^\+?[0-9\s\-()]{10,20}$", ErrorMessage = "Enter a valid phone number.")]
    public string Phone { get; set; } = "";
    [EmailAddress, StringLength(120)] public string? Email { get; set; }
    [StringLength(1000, ErrorMessage = "Please keep your note under 1,000 characters.")]
    public string? Message { get; set; }
    public string? Website { get; set; }
}

public sealed class PrayerRequestInput
{
    [Required(ErrorMessage = "Please enter your name."), StringLength(80)]
    public string Name { get; set; } = "";
    [StringLength(20), RegularExpression(@"^$|^\+?[0-9\s\-()]{10,20}$", ErrorMessage = "Enter a valid phone number.")]
    public string? Phone { get; set; }
    [EmailAddress, StringLength(120)] public string? Email { get; set; }
    [Required(ErrorMessage = "Please share how we can pray for you."), StringLength(1000)]
    public string Message { get; set; } = "";
    public string? Website { get; set; }
}
