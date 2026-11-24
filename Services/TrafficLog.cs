using System.Text.Json;
using System.Text.RegularExpressions;

namespace CovenantMedia.Services;

/// <summary>
/// A small, first-party visitor count. Nothing personal is stored: no cookie, no IP address, no user agent —
/// just a daily tally of which page was opened and which player was started, kept in App_Data as one JSON
/// file per month so it needs no database table and no third-party script on the page.
/// </summary>
public sealed class TrafficLog(IWebHostEnvironment environment, ILogger<TrafficLog> logger)
{
    private static readonly Regex SafePath = new(@"^[a-z0-9/\-_.]+$", RegexOptions.Compiled);
    private readonly object gate = new();
    private string Root => Path.Combine(environment.ContentRootPath, "App_Data", "traffic");

    public sealed record Day(DateTime Date, int Views, int Plays);
    public sealed record Row(string Label, int Count);
    public sealed record Summary(IReadOnlyList<Day> Days, IReadOnlyList<Row> TopPages, IReadOnlyList<Row> TopListens, int Views, int Plays);

    /// <summary>Records one view or play. Anything unexpected is ignored rather than thrown at the visitor.</summary>
    public void Record(string? path, string? kind)
    {
        if (kind is not ("view" or "play") || !TryNormalize(path, out var safe)) return;
        try
        {
            var file = Path.Combine(Root, DateTime.UtcNow.ToString("yyyy-MM") + ".json");
            lock (gate)
            {
                Directory.CreateDirectory(Root);
                var data = Read(file);
                var key = $"{DateTime.UtcNow:yyyy-MM-dd}|{kind}|{safe}";
                data[key] = data.TryGetValue(key, out var count) ? count + 1 : 1;
                var temp = file + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(data));
                File.Move(temp, file, true);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A full disk or a read-only App_Data must never break the page that reported the view.
            logger.LogDebug("Traffic entry was not saved: {Reason}", error.GetType().Name);
        }
    }

    public Summary Summarize(int days)
    {
        days = Math.Clamp(days, 1, 365);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        try
        {
            if (Directory.Exists(Root))
                foreach (var file in Directory.EnumerateFiles(Root, "*.json"))
                    foreach (var pair in Read(file)) counts[pair.Key] = counts.GetValueOrDefault(pair.Key) + pair.Value;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.LogWarning("Traffic history could not be read: {Reason}", error.GetType().Name);
        }

        var from = DateTime.UtcNow.Date.AddDays(-(days - 1));
        var byDay = new Dictionary<DateTime, (int Views, int Plays)>();
        var pages = new Dictionary<string, int>(StringComparer.Ordinal);
        var listens = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (key, count) in counts)
        {
            var parts = key.Split('|', 3);
            if (parts.Length != 3 || !DateTime.TryParse(parts[0], out var date) || date.Date < from) continue;
            var (kind, path) = (parts[1], parts[2]);
            var day = byDay.GetValueOrDefault(date.Date);
            if (kind == "view")
            {
                day.Views += count;
                pages[path] = pages.GetValueOrDefault(path) + count;
            }
            else
            {
                day.Plays += count;
                listens[path] = listens.GetValueOrDefault(path) + count;
            }
            byDay[date.Date] = day;
        }

        var series = Enumerable.Range(0, days).Select(offset => from.AddDays(offset))
            .Select(date => new Day(date, byDay.GetValueOrDefault(date).Views, byDay.GetValueOrDefault(date).Plays))
            .ToList();
        return new Summary(series,
            pages.OrderByDescending(pair => pair.Value).Take(10).Select(pair => new Row(pair.Key, pair.Value)).ToList(),
            listens.OrderByDescending(pair => pair.Value).Take(10).Select(pair => new Row(pair.Key, pair.Value)).ToList(),
            series.Sum(day => day.Views), series.Sum(day => day.Plays));
    }

    private static bool TryNormalize(string? path, out string safe)
    {
        safe = "";
        if (string.IsNullOrWhiteSpace(path)) return false;
        var value = path.Split('?', '#')[0].Trim().ToLowerInvariant();
        if (value.Length > 120) value = value[..120];
        if (!value.StartsWith('/') || value.StartsWith("/admin") || value.StartsWith("/api")) return false;
        if (!SafePath.IsMatch(value)) return false;
        safe = value;
        return true;
    }

    private static Dictionary<string, int> Read(string file)
    {
        try
        {
            return File.Exists(file)
                ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(file)) ?? new()
                : new();
        }
        catch (JsonException) { return new(); }
    }
}
