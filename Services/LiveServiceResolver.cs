using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Services;

/// <summary>What the public site should call live, and whether it was inferred from the weekly schedule.</summary>
public sealed record LiveServiceState(Service? Service, string? ScheduleName, DateTime? EndsAtUtc, bool FromSchedule);

/// <summary>
/// Decides the live state for the homepage, the watch page and the status poll. A service the media team marked
/// live wins. When nobody pressed Go live, a published service inside a scheduled service window is used
/// instead, so Sunday morning does not show "offline" while the stream is running. That fallback ends by itself
/// at the end of the window, so a forgotten broadcast never stays live for days.
/// </summary>
public sealed class LiveServiceResolver(MediaDbContext db)
{
    /// <summary>How far back a service may have started and still count as the current broadcast.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(5);

    public async Task<LiveServiceState> ResolveAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var marked = await db.Services.AsNoTracking().Include(x => x.Speaker).Include(x => x.Series)
            .Where(x => x.IsPublished && x.IsLive && x.StartsAtUtc <= utcNow && x.StartsAtUtc >= utcNow - Window)
            .OrderByDescending(x => x.StartsAtUtc).ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (marked is not null) return new LiveServiceState(marked, null, null, false);

        var slot = UpcomingServiceScheduler.InProgress(utcNow);
        if (slot is null) return new LiveServiceState(null, null, null, false);

        // A scheduled window is open. The service the team prepared for it is the newest published one that has
        // already started; without one there is nothing to play, so the site stays offline rather than showing a
        // live badge over an empty player.
        var scheduled = await db.Services.AsNoTracking().Include(x => x.Speaker).Include(x => x.Series)
            .Where(x => x.IsPublished && x.StartsAtUtc <= utcNow && x.StartsAtUtc >= utcNow - Window)
            .OrderByDescending(x => x.StartsAtUtc).ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return scheduled is null
            ? new LiveServiceState(null, slot.Value.Name, slot.Value.EndsAtUtc, false)
            : new LiveServiceState(scheduled, slot.Value.Name, slot.Value.EndsAtUtc, true);
    }
}
