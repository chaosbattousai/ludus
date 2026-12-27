namespace Ludus.Domain;

/// <summary>What the user may save. Each check gives the message to show, or null when it is right.</summary>
public static class EditRules
{
    public static string NameMissing => Texts.Get("game.name_missing");

    public static string? CheckTarget(string target, Func<string, bool> fileExists)
    {
        var isAddress = Uri.TryCreate(target, UriKind.Absolute, out var address) && !address.IsFile;
        var isProgram = !isAddress && Path.IsPathFullyQualified(target) && fileExists(target);
        return isAddress || isProgram ? null : Texts.Get("game.program_not_found");
    }

    /// <param name="id">The folder being edited, or null for a new one.</param>
    public static string? CheckFolder(string path, long? id, IReadOnlyList<LibraryFolder> known, Func<string, bool> folderExists)
    {
        if (path is [_, ':']) return Texts.Get("folders.drive");
        if (!Path.IsPathFullyQualified(path) || !folderExists(path)) return Texts.Get("folders.not_found");
        var others = known.Where(f => f.Id != id).Select(f => f.Path).ToList();
        if (others.Any(other => FolderPath.AreSame(other, path))) return Texts.Get("folders.repeated");
        return others.Any(other => FolderPath.Contains(other, path) || FolderPath.Contains(path, other)) ? Texts.Get("folders.overlaps") : null;
    }

    /// <summary>The code of the platform whose games are in a folder.</summary>
    public static string PlatformOf(string folder, Func<string, bool> folderExists) =>
        folderExists(Path.Combine(folder, "steamapps")) ? Platforms.Steam
        : Path.GetFileName(folder).ToLowerInvariant() switch
        {
            "xboxgames" => Platforms.Xbox,
            "ea games" => Platforms.Ea,
            "ubisoft games" => Platforms.Ubisoft,
            _ => Platforms.None
        };

    /// <param name="id">The text being edited, or null for a new one.</param>
    public static string? CheckExcludedText(string text, long? id, IReadOnlyList<ExcludedProgram> known)
    {
        if (text.Length == 0) return Texts.Get("exclusions.missing");
        return known.Any(e => e.Id != id && string.Equals(e.Text, text, StringComparison.OrdinalIgnoreCase)) ? Texts.Get("exclusions.repeated") : null;
    }

    /// <param name="id">The tag being edited, or null for a new one.</param>
    public static string? CheckTagName(string name, long? id, IReadOnlyList<Tag> known)
    {
        if (name.Length == 0) return NameMissing;
        return known.Any(t => t.Id != id && string.Equals(t.Title, name, StringComparison.CurrentCultureIgnoreCase)) ? Texts.Get("tags.repeated") : null;
    }

    /// <param name="id">The platform being edited, or null for a new one.</param>
    public static string? CheckPlatformName(string name, long? id, IReadOnlyList<Platform> known)
    {
        if (name.Length == 0) return NameMissing;
        return known.Any(p => p.Id != id && string.Equals(p.Title, name, StringComparison.CurrentCultureIgnoreCase)) ? Texts.Get("platforms.repeated") : null;
    }
}
