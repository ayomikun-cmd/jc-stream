namespace CovenantMedia.Infrastructure;

/// <summary>
/// The outcome of the start-up database migration, recorded once and then read by the /health probe.
/// Shared hosting gives no shell and no reliable stdout log, so the migration result has to be visible
/// over HTTP or it is effectively invisible: a failed migration would otherwise look identical to a
/// fresh deploy that simply has no new data.
/// </summary>
public sealed class SchemaStatus
{
    /// <summary>True when every migration was applied, false when one failed, null when never checked.</summary>
    public bool? IsCurrent { get; private set; }

    /// <summary>How many migrations were pending when the attempt started.</summary>
    public int PendingCount { get; private set; }

    /// <summary>A short canned explanation. Never exception text, because /health is anonymous.</summary>
    public string? Reason { get; private set; }

    public void Applied(int applied)
    {
        IsCurrent = true;
        PendingCount = 0;
        Reason = applied > 0 ? $"applied {applied} migration(s) on start-up" : null;
    }

    public void Failed(int pending)
    {
        IsCurrent = false;
        PendingCount = pending;
        Reason = "migration failed; check the start-up log for the exception";
    }

    public void Unreachable()
    {
        IsCurrent = null;
        PendingCount = 0;
        Reason = "database unreachable; migrations were skipped";
    }
}
