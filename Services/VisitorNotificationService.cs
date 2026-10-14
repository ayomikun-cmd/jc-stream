using System.Net;
using System.Net.Mail;

namespace CovenantMedia.Services;

/// <summary>Optional SMTP heads-up with no request details. Disabled until credentials are configured outside source control.</summary>
public sealed class VisitorNotificationService(IConfiguration configuration, ILogger<VisitorNotificationService> logger)
{
    public async Task<bool> SendNewRequestAlertAsync()
    {
        var section = configuration.GetSection("VisitorNotifications:Smtp");
        var host = section["Host"]; var from = section["From"]; var to = section["To"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to) || !int.TryParse(section["Port"], out var port)) return false;
        try
        {
            using var message = new MailMessage(from, to, "A new RCCG Jesus Covenant request was received", "A new visitor, prayer or care request has arrived. Sign in to the media-team admin inbox to review it.");
            using var client = new SmtpClient(host, port) { EnableSsl = true, DeliveryMethod = SmtpDeliveryMethod.Network, Timeout = 10000 };
            var username = section["Username"]; var password = section["Password"];
            if (!string.IsNullOrWhiteSpace(username)) client.Credentials = new NetworkCredential(username, password);
            await client.SendMailAsync(message);
            return true;
        }
        catch (Exception error)
        {
            logger.LogWarning("Visitor notification email was not sent ({ErrorType}). The request remains saved in the admin inbox.", error.GetType().Name);
            return false;
        }
    }
}
