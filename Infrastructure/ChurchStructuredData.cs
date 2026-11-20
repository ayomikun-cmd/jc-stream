namespace CovenantMedia.Infrastructure;

/// <summary>The "Church" details Google reads from every page. Built from the live address, not a hard-coded one.</summary>
public static class ChurchStructuredData
{
    public static Dictionary<string, object> Build(string origin) => new()
    {
        ["@context"] = "https://schema.org",
        ["@type"] = "Church",
        ["name"] = ChurchContact.Name,
        ["alternateName"] = "The Hall of Miracles",
        ["url"] = origin + "/",
        ["image"] = origin + "/images/rccg-logo-circle.png",
        ["telephone"] = ChurchContact.PhoneInternational,
        ["email"] = ChurchContact.Emails,
        ["sameAs"] = ChurchContact.SocialUrls,
        ["address"] = new Dictionary<string, object>
        {
            ["@type"] = "PostalAddress",
            ["streetAddress"] = "28 Osuntokun Avenue, Bodija",
            ["addressLocality"] = "Ibadan",
            ["addressRegion"] = "Oyo",
            ["addressCountry"] = "NG"
        },
        ["openingHoursSpecification"] = new[]
        {
            Hours("Sunday", "08:00", "11:50"),
            Hours("Tuesday", "17:00", "18:00"),
            Hours("Thursday", "17:00", "18:00")
        }
    };

    private static Dictionary<string, object> Hours(string day, string opens, string closes) => new()
    {
        ["@type"] = "OpeningHoursSpecification",
        ["dayOfWeek"] = "https://schema.org/" + day,
        ["opens"] = opens,
        ["closes"] = closes
    };
}
