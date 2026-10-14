using System.Globalization;
using System.Text;

namespace CovenantMedia.Services;

public static class GallerySlug
{
    public static string Create(string title, DateTime date, string id)
    {
        var normalized = title.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        var pendingDash = false;
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(character))
            {
                if (pendingDash && builder.Length > 0) builder.Append('-');
                builder.Append(char.ToLowerInvariant(character));
                pendingDash = false;
            }
            else pendingDash = true;
        }

        var titleSlug = builder.Length == 0 ? "church-gallery" : builder.ToString();
        var suffix = id.Length > 8 ? id[..8].ToLowerInvariant() : id.ToLowerInvariant();
        return $"{titleSlug}-{date:yyyy-MM-dd}-{suffix}";
    }
}
