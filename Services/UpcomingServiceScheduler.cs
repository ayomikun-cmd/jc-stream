namespace CovenantMedia.Services;

/// <summary>Weekly programme in WAT, converted to UTC for storage and countdown targets.</summary>
public static class UpcomingServiceScheduler
{
    private sealed record Slot(DayOfWeek Day, TimeSpan Time, TimeSpan Ends, string Name, int? WeekOfMonth = null);
    private static readonly Slot[] Slots = [
        new(DayOfWeek.Sunday, ChurchServiceSchedule.SundayFirstStarts, ChurchServiceSchedule.SundayFirstEnds, "Sunday first service"),
        new(DayOfWeek.Sunday, ChurchServiceSchedule.SundaySecondStarts, ChurchServiceSchedule.SundaySecondEnds, "Sunday second service"),
        new(DayOfWeek.Tuesday, ChurchServiceSchedule.DiggingDeepStarts, ChurchServiceSchedule.DiggingDeepEnds, "Tuesday · Digging Deep"),
        new(DayOfWeek.Thursday, ChurchServiceSchedule.FaithClinicStarts, ChurchServiceSchedule.FaithClinicEnds, "Thursday · Faith Clinic"),
        new(DayOfWeek.Saturday, ChurchServiceSchedule.HourOfMercyStarts, ChurchServiceSchedule.HourOfMercyEnds, "Hour of Mercy", ChurchServiceSchedule.HourOfMercyWeekOfMonth)
    ];

    /// <summary>The service that is on right now (between its start and end time in WAT), or null.</summary>
    public static (string Name, DateTime EndsAtUtc)? InProgress(DateTime utcNow)
    {
        var nowWat = DateTime.SpecifyKind(utcNow.ToUniversalTime().AddHours(1), DateTimeKind.Unspecified);
        foreach (var slot in Slots)
        {
            if (nowWat.DayOfWeek != slot.Day || slot.WeekOfMonth is int nth && ((nowWat.Day - 1) / 7 + 1) != nth) continue;
            var start = nowWat.Date + slot.Time;
            var end = nowWat.Date + slot.Ends;
            if (nowWat >= start && nowWat < end)
                return (slot.Name, DateTime.SpecifyKind(end.AddHours(-1), DateTimeKind.Utc));
        }
        return null;
    }

    public static (string Name, DateTime StartsAtUtc) Next(DateTime utcNow)
    {
        var nowWat = DateTime.SpecifyKind(utcNow.ToUniversalTime().AddHours(1), DateTimeKind.Unspecified);
        for (var day = 0; day <= 35; day++)
        {
            var date = nowWat.Date.AddDays(day);
            foreach (var slot in Slots)
            {
                if (date.DayOfWeek != slot.Day || slot.WeekOfMonth is int nth && ((date.Day - 1) / 7 + 1) != nth) continue;
                var startWat = date + slot.Time;
                if (startWat <= nowWat) continue;
                return (slot.Name, DateTime.SpecifyKind(startWat.AddHours(-1), DateTimeKind.Utc));
            }
        }
        throw new InvalidOperationException("Could not calculate the next church service.");
    }
}
