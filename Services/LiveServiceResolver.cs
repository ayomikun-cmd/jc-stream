using CovenantMedia.Data;
using CovenantMedia.Models;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Services;

/// <summary>What the public site should call live, and the scheduled window it was inferred from.</summary>
public sealed record LiveServiceState(Service? Service, string? ScheduleName, bool FromSchedule);

/// <summary>
/// Decides the live state for the homepage, the watch page and the status poll. A service the media team marked
/// live wins. When nobody pressed Go live, the newest published service inside a scheduled window is used
/// instead, so Sunday morning does not show "offline" while the stream is running. That fallback ends by itself
/// when the window ends, so a forgotten broadcast never stays live for days.
/// </summary>
public sealed class LiveServiceResolver(MediaDbContext db)
{
    /// <summary>How far back a service may have started and still count as the current broadcast.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(5);

    public async Task<LiveServiceState> ResolveAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        // One query serves both cases: a service marked live sorts first, otherwise the newest published one.
        var service = await db.Services.AsNoTracking().Include(x => x.Speaker).Include(x => x.Series)
            .Where(x => x.IsPublished && x.StartsAtUtc <= utcNow && x.StartsAtUtc >= utcNow - Window)
            .OrderByDescending(x => x.IsLive).ThenByDescending(x => x.StartsAtUtc).ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (service?.IsLive == true) return new LiveServiceState(service, null, false);

        var slot = UpcomingServiceScheduler.InProgress(utcNow);
        if (slot is null) return new LiveServiceState(null, null, false);

        // A scheduled window is open. The newest started service the team prepared is shown; without one there is
        // nothing to play, so the site stays offline rather than showing a live badge over an empty player.
        return new LiveServiceState(service, slot.Value.Name, service is not null);
    }
}
