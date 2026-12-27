using System.Globalization;

namespace Ludus.Data.Steam;

/// <summary>The time played that Steam keeps in this computer. Only reads.</summary>
public static class SteamPlayTimes
{
    private static readonly string[] Apps = ["UserLocalConfigStore", "Software", "Valve", "Steam", "apps"];

    /// <returns>Seconds, by id of the game. Null when the file cannot be trusted.</returns>
    public static IReadOnlyDictionary<string, long>? Read(string steam)
    {
        if (FileOfLastAccount(steam) is not { } file || SteamFile.ReadText(file) is not { } text || !VdfReader.IsComplete(text)) return null;

        var seconds = new Dictionary<string, long>();
        foreach (var (id, values) in VdfReader.Blocks(text, Apps))
        {
            if (uint.TryParse(values.GetValueOrDefault("playtime"), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)) seconds[id] = minutes * 60L;
        }

        return seconds;
    }

    /// <summary>Each account has its own, and the one in use is the last one that Steam wrote.</summary>
    private static string? FileOfLastAccount(string steam)
    {
        try
        {
            return new DirectoryInfo(Path.Combine(steam, "userdata")).EnumerateDirectories()
                .Select(account => new FileInfo(Path.Combine(account.FullName, "config", "localconfig.vdf")))
                .Where(file => file.Exists)
                .MaxBy(file => file.LastWriteTimeUtc)?.FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
