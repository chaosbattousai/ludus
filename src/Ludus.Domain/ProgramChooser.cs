namespace Ludus.Domain;

/// <summary>A program found inside the folder of a game.</summary>
/// <param name="RelativePath">From the folder of the game.</param>
public record ProgramFile(string RelativePath, long Size);

/// <summary>Tells the program that starts a game from its installers and tools: it is nearly always the largest one.</summary>
public static class ProgramChooser
{
    /// <returns>The relative path, or null when every program is excluded.</returns>
    public static string? Choose(IEnumerable<ProgramFile> files, IReadOnlyList<string> excluded)
    {
        var candidates = files.Where(f => !IsExcluded(f.RelativePath, excluded))
            .OrderBy(f => f.RelativePath.Count(c => c == '\\'))
            .ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (candidates.MaxBy(f => f.Size) is not { } largest) return null;

        // Some games keep spare copies of their program in subfolders, now and then slightly larger.
        var name = Path.GetFileName(largest.RelativePath);
        return candidates.First(f => string.Equals(Path.GetFileName(f.RelativePath), name, StringComparison.OrdinalIgnoreCase)).RelativePath;
    }

    public static bool IsExcluded(string path, IReadOnlyList<string> excluded) =>
        excluded.Any(text => text.Length > 0 && Path.GetFileName(path).Contains(text, StringComparison.OrdinalIgnoreCase));
}
