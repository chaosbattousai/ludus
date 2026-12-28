using System.Globalization;

namespace Ludus.Domain;

/// <summary>What the user may write about a session.</summary>
public static class SessionRules
{
    public const int MostMinutes = 24 * 60;

    /// <returns>Null when it is not a time.</returns>
    public static DateTime? ReadStart(DateTime? day, string time) =>
        day is { } date && TimeOnly.TryParse(time, CultureInfo.CurrentCulture, out var hour) ? date.Date + hour.ToTimeSpan() : null;

    /// <returns>The message to show, or null.</returns>
    public static string? Check(DateTime? start, int minutes, DateTime now)
    {
        if (start is not { } from) return Texts.Get("sessions.start_invalid");
        if (minutes is < 1 or > MostMinutes) return Texts.Format("settings.range", Texts.Get("sessions.minutes"), 1, MostMinutes);
        return from.AddMinutes(minutes) > now ? Texts.Get("sessions.future") : null;
    }
}
