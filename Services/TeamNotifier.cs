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
    private IConfigurationSection Smtp => configuration.GetSection("VisitorNotifications:Smtp");

    public bool IsConfigured
    {
        get
        {
            var section = Smtp;
            return !string.IsNullOrWhiteSpace(section["Host"]) && !string.IsNullOrWhiteSpace(section["From"])
                && !string.IsNullOrWhiteSpace(section["To"]) && int.TryParse(section["Port"], out _);
        }
    }

    public async Task<bool> SendAsync(string subject, string body)
    {
        if (!IsConfigured || !int.TryParse(Smtp["Port"], out var port))
        {
            logger.LogDebug("Team email was skipped because VisitorNotifications:Smtp is not configured.");
            return false;
        }
        try
        {
            using var message = new MailMessage(Smtp["From"]!, Smtp["To"]!, subject, body);
            using var client = new SmtpClient(Smtp["Host"], port) { EnableSsl = true, DeliveryMethod = SmtpDeliveryMethod.Network, Timeout = 10000 };
            var username = Smtp["Username"]; var password = Smtp["Password"];
            if (!string.IsNullOrWhiteSpace(username)) client.Credentials = new NetworkCredential(username, password);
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
}
