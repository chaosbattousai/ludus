namespace Ludus.Domain;

/// <summary>How the day of the last session is written.</summary>
public static class LastSession
{
    private const int DaysByName = 6;

    /// <returns>Empty when it was never played.</returns>
    public static string Text(DateTime? last, DateTime today)
    {
        if (last is not { } day) return "";

        return (today.Date - day.Date).Days switch
        {
            // The clock may have been set back.
            <= 0 => Texts.Get("time.today"),
            1 => Texts.Get("time.yesterday"),
            <= DaysByName and var days => Texts.Format("time.days_ago", days),
            _ when day.Year == today.Year => ShortDates.DayMonth(day),
            _ => ShortDates.MonthYear(day)
        };
    }
}
