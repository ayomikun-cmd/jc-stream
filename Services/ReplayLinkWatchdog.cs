using CovenantMedia.Data;
using Microsoft.EntityFrameworkCore;

namespace CovenantMedia.Services;

/// <summary>
/// Tests published recording links every few hours so a video that disappears upstream is noticed without
/// anyone opening the admin. The result is stored on the service (the Replays screen shows it), and when a link
/// newly stops working the team is emailed once, so a dead player is never left visible for weeks.
/// </summary>
public sealed class ReplayLinkWatchdog(IServiceScopeFactory scopes, ILogger<ReplayLinkWatchdog> logger) : BackgroundService
{
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private const int MaxLinksPerRun = 60;
    // Remembered for this process only, so a restart may repeat one email but never one per run.
    private readonly HashSet<int> _reportedDead = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Give start-up migrations and the rest of the site a quiet few minutes first.
        try { await Task.Delay(FirstCheckDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try { await CheckAsync(stoppingToken); }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogWarning("The replay link check could not finish ({ErrorType}).", error.GetType().Name);
            }
            try { await Task.Delay(Interval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var checker = scope.ServiceProvider.GetRequiredService<RecordingLinkChecker>();
        var notifier = scope.ServiceProvider.GetRequiredService<TeamNotifier>();

        var services = await db.Services
            .Where(x => x.IsPublished && (x.FacebookRecordingUrl != null || x.YouTubeRecordingUrl != null || x.VideoRecordingUrl != null))
            .OrderByDescending(x => x.StartsAtUtc).Take(MaxLinksPerRun).ToListAsync(cancellationToken);
        if (services.Count == 0) return;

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
        if (newlyDead.Count == 0) return;

        var lines = string.Join("\n", newlyDead.Select(x => $"- {x.Title} · {x.StartsAtUtc.AddHours(1):dd MMM yyyy}"));
        var sent = await notifier.SendAsync(
            $"{newlyDead.Count} replay link{(newlyDead.Count == 1 ? "" : "s")} stopped working",
            $"These recordings no longer play, so their message pages show a dead player:\n\n{lines}\n\n" +
            "Sign in to the media team, open Replays, and replace or remove each link. Nothing on the site was changed.");
        if (sent) logger.LogInformation("Emailed the team about {Count} broken replay link(s).", newlyDead.Count);
        else logger.LogWarning("{Count} replay link(s) stopped working and the team was not emailed.", newlyDead.Count);
    }
}
