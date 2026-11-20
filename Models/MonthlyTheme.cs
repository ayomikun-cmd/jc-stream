using System.ComponentModel.DataAnnotations;

namespace CovenantMedia.Models;

public sealed class MonthlyTheme
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Theme { get; set; } = "Before The Heaven Open";

    [StringLength(500)]
    public string? ScriptureReferences { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
