using System.Net;
using System.Net.Mail;

namespace CovenantMedia.Services;

/// <summary>
/// Optional email to the church team through the SMTP account in configuration
/// (VisitorNotifications:Smtp:Host, Port, From, To, Username, Password). When those values are absent every send
/// is skipped and reports false, so a host without a mail account keeps the site working. The messages say what
/// arrived and where to look; a member's own words stay in the admin area, never in email.
/// </summary>
public sealed class TeamNotifier(IConfiguration configuration, ILogger<TeamNotifier> logger)
{
    private (string Host, int Port, string From, string To, string? Username, string? Password)? Settings
    {
        get
        {
            var section = configuration.GetSection("VisitorNotifications:Smtp");
            var host = section["Host"];
            var from = section["From"];
            var to = section["To"];
            return int.TryParse(section["Port"], out var port)
                && !string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(from) && !string.IsNullOrWhiteSpace(to)
                ? (host, port, from, to, section["Username"], section["Password"])
                : null;
        }
    }

    public async Task<bool> SendAsync(string subject, string body)
    {
        if (Settings is not { } settings)
        {
            logger.LogDebug("Team email was skipped because VisitorNotifications:Smtp is not configured.");
            return false;
        }
        try
        {
            using var message = new MailMessage(settings.From, settings.To, subject, body);
            using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = true, DeliveryMethod = SmtpDeliveryMethod.Network, Timeout = 10000 };
            if (!string.IsNullOrWhiteSpace(settings.Username)) client.Credentials = new NetworkCredential(settings.Username, settings.Password);
            await client.SendMailAsync(message);
            return true;
        }
        catch (Exception error)
        {
            logger.LogWarning("Team email was not sent ({ErrorType}). The item remains saved in the admin area.", error.GetType().Name);
            return false;
        }
    }

    /// <summary>A visitor, prayer or care request arrived from the public forms.</summary>
    public Task<bool> SendNewRequestAsync() => SendAsync(
        "A new RCCG Jesus Covenant request was received",
        "A new visitor, prayer or care request has arrived. Sign in to the media-team admin inbox to review it.");

    /// <summary>A testimony was shared and is waiting for approval.</summary>
    public Task<bool> SendNewTestimonyAsync() => SendAsync(
        "A new testimony is waiting for review",
        "A testimony was shared on the website. It stays hidden until a church administrator reviews and approves it. Sign in to the media team, open Testimonies, and approve or delete it.");
}
