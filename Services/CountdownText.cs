using System.Globalization;

namespace CovenantMedia.Services;

/// <summary>
/// How a service time is written for the browser. The countdown reads a machine instant from the datetime
/// attribute; the text inside the element is what a visitor sees before that script runs, or instead of it when
/// the script cannot run at all.
/// </summary>
public static class CountdownText
{
    /// <summary>
    /// The instant in the ECMAScript date-time format: three millisecond digits and Z. .NET's "O" writes seven
    /// fractional digits, which is outside that format and left to each browser's own parser.
    /// </summary>
    public static string Instant(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc)
            .ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    /// <summary>The same instant in West Africa Time (UTC+1), the clock the site tells visitors it uses.</summary>
    public static string WatLabel(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).AddHours(1).ToString("ddd, d MMM · h:mm tt")
        + " WAT";
}
