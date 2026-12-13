namespace TimeTrack.Web.Helpers;

public static class DateHelper
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public static DateOnly WeekStart(DateOnly date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-offset);
    }

    public static bool IsWeekend(DateOnly date) =>
        date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public static string Iso(this DateOnly date) => date.ToString("yyyy-MM-dd");
}
