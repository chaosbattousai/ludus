namespace Ludus.Domain;

/// <summary>How the time played is written.</summary>
public static class PlayTime
{
    /// <returns>Empty under a minute.</returns>
    public static string Text(long seconds) => seconds switch
    {
        < 60 => "",
        < 3600 => Texts.Format("time.minutes", seconds / 60),
        _ => Texts.Format("time.hours", seconds / 3600)
    };

    /// <summary>With the minutes also after an hour, for a day or a week.</summary>
    public static string Exact(long seconds) => seconds >= 3600 && seconds % 3600 >= 60
        ? Texts.Format("time.hours_minutes", seconds / 3600, seconds % 3600 / 60)
        : Text(seconds);
}
