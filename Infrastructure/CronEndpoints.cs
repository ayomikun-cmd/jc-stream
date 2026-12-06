using System.Security.Cryptography;
using System.Text;
using CovenantMedia.Services;

namespace CovenantMedia.Infrastructure;

/// <summary>
/// The scheduled work Vercel calls. The container scales to zero when nobody is on the site, which stops an
/// in-process timer, so the platform requests these endpoints on the schedule in vercel.json instead. Each
/// endpoint does exactly what the old hosted service did once per tick, and nothing else.
/// </summary>
public static class CronEndpoints
{
    public static void MapCronEndpoints(this WebApplication app)
    {
        // Collects new Facebook Page and Instagram photos into the review inbox. Approval is still manual.
        app.MapGet("/api/cron/social-import", async (HttpContext context, IConfiguration config, SocialImporter importer, ILogger<SocialImporter> logger) =>
        {
            if (!Authorized(context, config)) return Results.Unauthorized();
            try
            {
                var run = await importer.RunAsync(context.RequestAborted);
                if (run.Added > 0) logger.LogInformation("Collected {Count} photo(s) from Facebook or Instagram for approval.", run.Added);
                return Results.Json(new { run.AtUtc, run.Found, run.Added, run.AlreadyKnown, run.DownloadFailures, run.Failed, run.Note });
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogWarning(error, "The social photo check could not run.");
                return Results.Json(new { error = "The social photo check could not run." }, statusCode: StatusCodes.Status500InternalServerError);
            }
        });

        // Tests published replay links and emails the team about the ones that newly stopped playing.
        app.MapGet("/api/cron/replay-check", async (HttpContext context, IConfiguration config, ReplayLinkWatchdog watchdog, ILogger<ReplayLinkWatchdog> logger) =>
        {
            if (!Authorized(context, config)) return Results.Unauthorized();
            try
            {
                var result = await watchdog.RunOnceAsync(context.RequestAborted);
                return Results.Json(new { result.Checked, result.Dead, result.NewlyReported, result.Emailed });
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogWarning(error, "The replay link check could not run.");
                return Results.Json(new { error = "The replay link check could not run." }, statusCode: StatusCodes.Status500InternalServerError);
            }
        });
    }

    /// <summary>
    /// Vercel sends "Authorization: Bearer $CRON_SECRET" for a cron request. With no CRON_SECRET configured the
    /// endpoints refuse every call, so a public URL can never trigger a job by itself.
    /// </summary>
    private static bool Authorized(HttpContext context, IConfiguration config)
    {
        var secret = config["CRON_SECRET"];
        if (string.IsNullOrWhiteSpace(secret)) return false;
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return false;
        var presented = Encoding.UTF8.GetBytes(header["Bearer ".Length..]);
        return CryptographicOperations.FixedTimeEquals(presented, Encoding.UTF8.GetBytes(secret));
    }
}
