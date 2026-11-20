namespace CovenantMedia.Infrastructure;

/// <summary>
/// One place for the church's contact details and social pages. Footer, home page, messages page and the
/// structured data for Google all read from here, so a change is made once.
/// </summary>
public static class ChurchContact
{
    public const string Name = "RCCG Jesus Covenant";
    public const string PhoneDisplay = "0805 605 1932";
    public const string PhoneInternational = "+2348056051932";
    public const string WhatsAppUrl = "https://wa.me/2348056051932";

    public const string EmailPrimary = "rccgjesuscovenant@yahoo.com";
    public const string EmailSecondary = "rccgjesuscovenantibadan@gmail.com";
    public static readonly string[] Emails = [EmailPrimary, EmailSecondary];

    public const string FacebookUrl = "https://www.facebook.com/RCCGJCIbadan";
    // Where the service videos currently live until they are also uploaded here.
    public const string FacebookVideosUrl = "https://www.facebook.com/RCCGJCIbadan/videos";
    // The tracking parts of the shared links (utm_source, obrf, si) are removed on purpose.
    public const string InstagramUrl = "https://www.instagram.com/jesuscovenant_28/";
    public const string YouTubeUrl = "https://www.youtube.com/@rccgjesuscovenant_28";
    public static readonly string[] SocialUrls = [FacebookUrl, InstagramUrl, YouTubeUrl];

    public const string AddressLine = "28 Osuntokun Avenue, Bodija, Ibadan";
    public const string DirectionsUrl = "https://www.google.com/maps/search/?api=1&query=28%20Osuntokun%20Avenue%2C%20Bodija%2C%20Ibadan";
}
