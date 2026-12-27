namespace Ludus.Domain;

/// <summary>The fixed limits inside which the user edits the settings.</summary>
public static class SettingsRules
{
    /// <summary>The message for the first value out of range, or null.</summary>
    public static string? Validate(AppSettings settings) =>
        Range("Columnas", settings.Columns, 2, 5)
        ?? Range("Segundos", settings.MeterIntervalSeconds, 1, 60)
        ?? Range("Intentos", settings.MaxPinAttempts, 1, 10)
        ?? Range("Espera", settings.PinWaitSeconds, 30, 86400);

    /// <summary>Making the PIN easier to guess, or leaving adult games in sight, needs the PIN.</summary>
    public static bool RequiresPin(AppSettings before, AppSettings after) =>
        before.MaxPinAttempts != after.MaxPinAttempts || before.PinWaitSeconds != after.PinWaitSeconds ||
        (before.MarkAdult && !after.MarkAdult);

    private static string? Range(string label, int value, int min, int max) =>
        value < min || value > max ? $"{label}: entre {min} y {max}." : null;
}
