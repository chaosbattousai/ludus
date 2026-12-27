using Ludus.Data.Folders;
using Ludus.Domain;

namespace Ludus.Data.Ubisoft;

/// <summary>Finds the games installed by Ubisoft Connect. Only reads.</summary>
/// <param name="installs">What Ubisoft Connect says that is installed; null when that cannot be known.</param>
public class UbisoftScanner(Func<IReadOnlyList<UbisoftInstall>?> installs) : IGameScanner
{
    /// <summary>The file that each game has inside its folder.</summary>
    public const string Manifest = "uplay_install.manifest";

    public string PlatformCode => Platforms.Ubisoft;

    public ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games)
    {
        var enabled = known.Where(f => f.IsEnabled).Select(f => FolderPath.Normalize(f.Path)).ToList();
        // The files of a game do not say its number, so without the list nothing can be told about the known ones.
        if (installs() is not { } listed) return new ScanOutput(null, enabled.Select(path => new ScannedLibrary(path, false, [])).ToList());

        var byLibrary = listed
            .Select(install => (Library: StoreFolder.LibraryOf(install.Folder), Install: install))
            .Where(i => i.Library is not null && IsThereOrUnknown(i.Install))
            .ToLookup(i => i.Library!, i => i.Install, StringComparer.OrdinalIgnoreCase);
        var detected = byLibrary.Select(l => l.Key).ToList();
        var disabled = known.Where(f => !f.IsEnabled).Select(f => f.Path).ToList();
        var libraries = detected
            .Concat(known.Where(f => f is { IsEnabled: true, IsDetected: false }).Select(f => FolderPath.Normalize(f.Path)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(path => !disabled.Any(d => FolderPath.AreSame(d, path)))
            .Select(path => Directory.Exists(path)
                ? new ScannedLibrary(path, true, byLibrary[path].Select(ToGame).ToList())
                : new ScannedLibrary(path, false, []))
            .ToList();
        return new ScanOutput(detected, libraries);
    }

    /// <summary>The list keeps games deleted by hand; on a drive that is missing, nothing was.</summary>
    private static bool IsThereOrUnknown(UbisoftInstall install)
    {
        var folder = FolderPath.Normalize(install.Folder);
        return File.Exists(Path.Combine(folder, Manifest)) || !Directory.Exists(Path.GetPathRoot(folder));
    }

    private static ScannedGame ToGame(UbisoftInstall install)
    {
        var folder = Path.GetFileName(FolderPath.Normalize(install.Folder));
        var name = new[] { install.Name ?? "", folder }.Select(NameMatcher.WithoutMarks).FirstOrDefault(n => n.Length > 0) ?? folder;
        return new ScannedGame(install.Id.ToString(), name, $"uplay://launch/{install.Id}/0", null) { FolderName = folder };
    }
}
