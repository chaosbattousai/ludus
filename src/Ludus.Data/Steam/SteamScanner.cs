using System.Globalization;
using Ludus.Domain;

namespace Ludus.Data.Steam;

/// <summary>Finds the installed Steam games in every library, on any drive. Only reads.</summary>
public class SteamScanner(Func<string?> steamPath) : IGameScanner
{
    private const string RedistributablesId = "228980";
    private const int InstalledFlag = 4;

    public string PlatformCode => "steam";

    public ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games)
    {
        if (steamPath() is not { Length: > 0 } steam) return new ScanOutput(null, []);

        var detected = DetectedFolders(steam);
        var disabled = known.Where(f => !f.IsEnabled).Select(f => f.Path).ToList();
        var libraries = (detected ?? [])
            .Concat(known.Where(f => f is { IsEnabled: true, IsDetected: false }).Select(f => FolderPath.Normalize(f.Path)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(path => !disabled.Any(d => FolderPath.AreSame(d, path)))
            .Select(ReadLibrary)
            .ToList();
        return new ScanOutput(detected, libraries);
    }

    /// <returns>Null when the list cannot be trusted: missing, cut short or without a single library.</returns>
    private static List<string>? DetectedFolders(string steam)
    {
        if (ReadText(Path.Combine(steam, "steamapps", "libraryfolders.vdf")) is not { } text || !VdfReader.IsComplete(text))
        {
            return null;
        }

        var paths = VdfReader.Pairs(text)
            .Where(p => p.Key == "path" && p.Value.Length > 0)
            .Select(p => FolderPath.Normalize(p.Value))
            .ToList();
        return paths.Count > 0 ? paths : null;
    }

    private static ScannedLibrary ReadLibrary(string path)
    {
        try
        {
            var games = Directory.GetFiles(Path.Combine(path, "steamapps"), "appmanifest_*.acf")
                .Select(ReadManifest)
                .OfType<ScannedGame>()
                .ToList();
            return new ScannedLibrary(path, true, games);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new ScannedLibrary(path, false, []);
        }
    }

    /// <returns>Null for what is not an installed game, or cannot be understood.</returns>
    /// <exception cref="IOException">The file is there but cannot be read, so nothing is known about its game.</exception>
    private static ScannedGame? ReadManifest(string file)
    {
        string text;
        try
        {
            text = ReadShared(file);
        }
        catch (FileNotFoundException)
        {
            // Uninstalled since the folder was listed.
            return null;
        }

        var values = VdfReader.Pairs(text).DistinctBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value);
        if (!values.TryGetValue("appid", out var id) || !uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
            id == RedistributablesId ||
            !values.TryGetValue("name", out var name) || name.Length == 0 ||
            !values.TryGetValue("stateflags", out var state) || !int.TryParse(state, out var flags) || (flags & InstalledFlag) == 0)
        {
            return null;
        }

        return new ScannedGame(id, name, $"steam://rungameid/{id}", LastPlayed(values.GetValueOrDefault("lastplayed")));
    }

    /// <summary>Steam writes Unix seconds, and 0 for never; the app keeps local time.</summary>
    private static DateTime? LastPlayed(string? seconds) =>
        uint.TryParse(seconds, out var value) && value > 0
            ? DateTimeOffset.FromUnixTimeSeconds(value).LocalDateTime
            : null;

    /// <summary>Steam may be writing the file, and then the usual way of opening it is refused.</summary>
    private static string ReadShared(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string? ReadText(string file)
    {
        try
        {
            return ReadShared(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
