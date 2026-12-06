using CovenantMedia.Data;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Services;

/// <summary>
/// Tests published recording links so a video that disappears upstream is noticed without anyone opening the
/// admin. The result is stored on the service (the Replays screen shows it), and when a link newly stops working
/// the team is emailed once, so a dead player is never left visible for weeks. One run is one Vercel cron
/// request; see Infrastructure/CronEndpoints.cs.
/// </summary>
public sealed class ReplayLinkWatchdog(IServiceScopeFactory scopes, ILogger<ReplayLinkWatchdog> logger)
{
    private const int MaxLinksPerRun = 60;
    // Remembered while the container stays warm, so a cold start may repeat one email but never one per run.
    private readonly HashSet<int> _reportedDead = [];

    public async Task<ReplayWatchResult> RunOnceAsync(CancellationToken cancellationToken)
    {
        var (checkedCount, deadCount, newlyReported, emailed) = await CheckAsync(cancellationToken);
        return new ReplayWatchResult(checkedCount, deadCount, newlyReported, emailed);
    }

    private async Task<(int Checked, int Dead, int NewlyReported, bool Emailed)> CheckAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<RecordingLinkChecker>();
        var notifier = scope.ServiceProvider.GetRequiredService<TeamNotifier>();

        var services = await db.Services
            .Where(x => x.IsPublished && (x.FacebookRecordingUrl != null || x.YouTubeRecordingUrl != null || x.VideoRecordingUrl != null))
            .OrderByDescending(x => x.StartsAtUtc).Take(MaxLinksPerRun).ToListAsync(cancellationToken);
        if (services.Count == 0) return (0, 0, 0, false);

        // Three at a time: enough to finish quickly, gentle on Facebook and YouTube.
        var gate = new SemaphoreSlim(3);
        var results = await Task.WhenAll(services.Select(async item =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                var url = !string.IsNullOrWhiteSpace(item.FacebookRecordingUrl) ? item.FacebookRecordingUrl!
                    : !string.IsNullOrWhiteSpace(item.YouTubeRecordingUrl) ? item.YouTubeRecordingUrl!
                    : item.VideoRecordingUrl!;
                return (item, check: await checker.CheckAsync(url, cancellationToken));
            }
            catch (Exception error)
            {
                // One unusable link must not abort the run, or the others would never be checked or saved.
                logger.LogWarning("A replay link could not be tested for service {Id} ({ErrorType}).", item.Id, error.GetType().Name);
                return (item, check: new RecordingCheck("unknown", "The link could not be tested from the church website."));
            }
            finally { gate.Release(); }
        }));

        var now = DateTime.UtcNow;
        foreach (var (item, check) in results)
        {
            item.RecordingCheckStatus = check.Status;
            item.RecordingCheckNote = check.Note.Length > 300 ? check.Note[..300] : check.Note;
            item.RecordingCheckedAtUtc = now;
        }
        await db.SaveChangesAsync(cancellationToken);

        var dead = results.Where(x => x.check.Dead).Select(x => x.item).ToList();
        var newlyDead = dead.Where(x => _reportedDead.Add(x.Id)).ToList();
        // Remember only what is still dead, so a repaired link that dies again is reported once more.
        _reportedDead.IntersectWith(dead.Select(x => x.Id));
        if (newlyDead.Count == 0) return (services.Count, dead.Count, 0, false);

        var lines = string.Join("\n", newlyDead.Select(x => $"- {x.Title} · {x.StartsAtUtc.AddHours(1):dd MMM yyyy}"));
        var sent = await notifier.SendAsync(
            $"{newlyDead.Count} replay link{(newlyDead.Count == 1 ? "" : "s")} stopped working",
            $"These recordings no longer play, so their message pages show a dead player:\n\n{lines}\n\n" +
            "Sign in to the media team, open Replays, and replace or remove each link. Nothing on the site was changed.");
        if (sent) logger.LogInformation("Emailed the team about {Count} broken replay link(s).", newlyDead.Count);
        else logger.LogWarning("{Count} replay link(s) stopped working and the team was not emailed.", newlyDead.Count);
        return (services.Count, dead.Count, newlyDead.Count, sent);
    }
}

/// <summary>What one watchdog run did, returned to the cron endpoint so the platform log shows it.</summary>
public sealed record ReplayWatchResult(int Checked, int Dead, int NewlyReported, bool Emailed);
