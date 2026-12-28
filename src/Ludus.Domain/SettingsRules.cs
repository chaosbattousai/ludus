namespace Ludus.Domain;

/// <summary>The fixed limits inside which the user edits the settings.</summary>
public static class SettingsRules
{
    /// <summary>The message for the first value out of range, or null.</summary>
    public static string? Validate(AppSettings settings) =>
        Range(Texts.Get("general.columns"), settings.Columns, 2, 5)
        ?? Range(Texts.Get("settings.seconds"), settings.MeterIntervalSeconds, 1, 60)
        ?? Range(Texts.Get("pin.attempts"), settings.MaxPinAttempts, 1, 10)
        ?? Range(Texts.Get("pin.wait"), settings.PinWaitSeconds, 30, 86400)
        ?? Range(Texts.Get("general.tags_per_game"), settings.SteamTagLimit, 1, 20)
        ?? Range(Texts.Get("general.summary_seconds"), settings.SummarySeconds, 0, 60);

    /// <summary>Making the PIN easier to guess, or leaving adult games in sight, needs the PIN.</summary>
    public static bool RequiresPin(AppSettings before, AppSettings after) =>
        before.MaxPinAttempts != after.MaxPinAttempts || before.PinWaitSeconds != after.PinWaitSeconds ||
        (before.MarkAdult && !after.MarkAdult);

    private static string? Range(string label, int value, int min, int max) =>
        value < min || value > max ? Texts.Format("settings.range", label, min, max) : null;
}
