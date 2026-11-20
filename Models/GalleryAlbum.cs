using System.ComponentModel.DataAnnotations;
namespace CovenantMedia.Models;
public class GalleryAlbum
{
 [StringLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
 [Required, StringLength(120)] public string Title { get; set; } = "";
 [Required, StringLength(180)] public string Slug { get; set; } = "";
 [StringLength(1000)] public string? Description { get; set; }
 [StringLength(32)] public string? CoverPhotoId { get; set; }
 public DateTime Date { get; set; } = DateTime.Today;
 public bool Published { get; set; }
 public List<GalleryPhoto> Photos { get; set; } = [];
}
public class GalleryPhoto
{
 public string Id { get; set; } = Guid.NewGuid().ToString("N");
 [Required, StringLength(32)] public string AlbumId { get; set; } = "";
 public GalleryAlbum? Album { get; set; }
 public string File { get; set; } = "";
 [StringLength(300)] public string Caption { get; set; } = "";
 [StringLength(300)] public string AltText { get; set; } = "";
 public bool Seed { get; set; }
 public int SortOrder { get; set; }
}

public sealed class GalleryAlbumCard
{
 public string Slug { get; set; } = "";
 public string Title { get; set; } = "";
 public string? Description { get; set; }
 public DateTime Date { get; set; }
 public string CoverPhotoId { get; set; } = "";
 public int PhotoCount { get; set; }
}

public sealed class GalleryPhotoDescriptionInput
{
 public string Id { get; set; } = "";
 // Both fields are optional in the editor, so they must be nullable: on a non-nullable string MVC adds an
 // implicit required rule, and pressing Save with an empty box would silently refuse to save the photo text.
 [StringLength(300)] public string? Caption { get; set; }
 [StringLength(300)] public string? AltText { get; set; }
}
