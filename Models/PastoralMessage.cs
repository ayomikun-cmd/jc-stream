using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CovenantMedia.Models;

public class PastoralMessage
{
    [StringLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [Required, StringLength(160)] public string Title { get; set; } = "";
    [StringLength(100)] public string? ScriptureReference { get; set; }
    [Required, StringLength(2500)] public string ScriptureText { get; set; } = "";
    [Required, StringLength(6000)] public string Message { get; set; } = "";
    public DateTime? PostedAtUtc { get; set; }
    [NotMapped]
    public DateOnly? PostedOn
    {
        get => PostedAtUtc.HasValue ? DateOnly.FromDateTime(PostedAtUtc.Value.AddHours(1)) : null;
        set => PostedAtUtc = value.HasValue ? DateTime.SpecifyKind(value.Value.ToDateTime(TimeOnly.MinValue).AddHours(-1), DateTimeKind.Utc) : null;
    }
    public bool IsPublished { get; set; }
}
