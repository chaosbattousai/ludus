namespace Ludus.Domain;

/// <summary>Dates with the names of the language in use, which may not be the one of Windows.</summary>
public static class ShortDates
{
    public static string DayMonth(DateTime day) => Texts.Format("time.day_month", day.Day, Name(Texts.Get("time.short_months"), 12, day.Month - 1) ?? day.Month.ToString("00"));

    public static string MonthYear(DateTime day) => Texts.Format("time.month_year", Name(Texts.Get("time.short_months"), 12, day.Month - 1) ?? day.Month.ToString("00"), day.Year);

    public static string Weekday(DateTime day) => Name(Texts.Get("time.short_days"), 7, (int)day.DayOfWeek) ?? day.Day.ToString();

    /// <returns>Null when it is badly translated.</returns>
    private static string? Name(string list, int count, int index)
    {
        var names = list.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return names.Length == count ? names[index] : null;
    }
}
