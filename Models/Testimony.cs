using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

public sealed class Testimony
{
    [StringLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [StringLength(80)] public string? PublicDisplayName { get; set; }
    [Required, StringLength(2500)] public string Story { get; set; } = "";
    public bool ConsentToPublish { get; set; }
    public bool IsApproved { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class TestimonySubmissionInput
{
    [StringLength(80)] public string? PublicDisplayName { get; set; }
    [Required(ErrorMessage = "Please share your testimony."), StringLength(2500)] public string Story { get; set; } = "";
    [Range(typeof(bool), "true", "true", ErrorMessage = "Please confirm that the church may publish this testimony after review.")]
    public bool ConsentToPublish { get; set; }
    public string? Website { get; set; }
}
