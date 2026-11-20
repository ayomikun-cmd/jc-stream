namespace CovenantMedia.Services;

/// <summary>Public service times in WAT. Keep this as the shared source for page copy and scheduling.</summary>
public static class ChurchServiceSchedule
{
    public const string SundayFirst = "8:00–9:50 am";
    public const string SundaySecond = "9:50–11:50 am";
    public const string DiggingDeep = "5:00–6:00 pm";
    public const string FaithClinic = "5:00–6:00 pm";
    public const string HourOfMercy = "8:00–9:30 am";

    public static readonly TimeSpan SundayFirstStarts = new(8, 0, 0);
    public static readonly TimeSpan SundaySecondStarts = new(9, 50, 0);
    public static readonly TimeSpan DiggingDeepStarts = new(17, 0, 0);
    public static readonly TimeSpan FaithClinicStarts = new(17, 0, 0);
    public static readonly TimeSpan HourOfMercyStarts = new(8, 0, 0);
    public static readonly TimeSpan SundayFirstEnds = new(9, 50, 0);
    public static readonly TimeSpan SundaySecondEnds = new(11, 50, 0);
    public static readonly TimeSpan DiggingDeepEnds = new(18, 0, 0);
    public static readonly TimeSpan FaithClinicEnds = new(18, 0, 0);
    public static readonly TimeSpan HourOfMercyEnds = new(9, 30, 0);
    public const int HourOfMercyWeekOfMonth = 3;
}
