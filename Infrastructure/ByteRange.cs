namespace CovenantMedia.Infrastructure;

/// <summary>
/// The one byte range an audio element or browser asks for. Players request a single range at a time, so a
/// multi-range header is answered with the whole file rather than a 206 the caller would have to assemble.
/// </summary>
public static class ByteRange
{
    /// <summary>Where the answer starts and ends (inclusive), whether it is a partial answer, and whether the
    /// request asked for bytes this file does not have.</summary>
    public readonly record struct Result(long Start, long End, bool IsPartial, bool Unsatisfiable);

    public static Result Parse(string? header, long total)
    {
        var whole = new Result(0, Math.Max(0, total - 1), false, false);
        if (total <= 0 || string.IsNullOrWhiteSpace(header)) return whole;
        header = header.Trim();
        if (!header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return whole;
        var value = header["bytes=".Length..].Trim();
        if (value.Contains(',')) return whole;
        var dash = value.IndexOf('-');
        if (dash < 0) return whole;
        var fromText = value[..dash].Trim();
        var toText = value[(dash + 1)..].Trim();

        long start, end;
        if (fromText.Length == 0)
        {
            // "-2048" asks for the last 2048 bytes.
            if (!long.TryParse(toText, out var suffix) || suffix <= 0) return whole;
            start = Math.Max(0, total - suffix);
            end = total - 1;
        }
        else
        {
            if (!long.TryParse(fromText, out start) || start < 0) return whole;
            if (start >= total) return new Result(start, start, true, true);
            if (toText.Length == 0) end = total - 1;
            else if (!long.TryParse(toText, out end) || end < start) return new Result(start, start, true, true);
        }
        if (end >= total) end = total - 1;
        return new Result(start, end, true, false);
    }
}
