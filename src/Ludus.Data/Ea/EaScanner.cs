using System.Xml.Linq;
using Ludus.Data.Folders;
using Ludus.Domain;

namespace Ludus.Data.Ea;

/// <summary>Finds the games installed by the EA app. Only reads.</summary>
/// <param name="installFolders">The folder of each game that Windows has as installed; null when that cannot be known.</param>
public class EaScanner(Func<IReadOnlyList<string>?> installFolders) : IGameScanner
{
    /// <summary>The file that each game has inside its folder.</summary>
    public const string Manifest = @"__Installer\installerdata.xml";

    public string PlatformCode => Platforms.Ea;

    public ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games)
    {
        var detected = installFolders()?
            .Select(StoreFolder.LibraryOf)
            .OfType<string>()
            // Windows may have forgotten the games of a folder that it gave before.
            .Concat(known.Where(f => f.IsDetected).Select(f => FolderPath.Normalize(f.Path)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(HasGamesOrIsUnknown)
            .ToList();
        var disabled = known.Where(f => !f.IsEnabled).Select(f => f.Path).ToList();
        var libraries = (detected ?? [])
            // Without the list of Windows, the folders it gave before are still good.
            .Concat(known.Where(f => f.IsEnabled && (detected is null || !f.IsDetected)).Select(f => FolderPath.Normalize(f.Path)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(path => !disabled.Any(d => FolderPath.AreSame(d, path)))
            .Select(path => StoreFolder.Read(path, games, Manifest, ReadManifest))
            .ToList();
        return new ScanOutput(detected, libraries);
    }

    /// <summary>Windows still lists what was deleted by hand; on a drive that is missing, nothing was.</summary>
    private static bool IsThereOrUnknown(string library) => Directory.Exists(library) || !Directory.Exists(Path.GetPathRoot(library));

    private static bool HasGamesOrIsUnknown(string library)
    {
        try
        {
            return Directory.Exists(library)
                ? Directory.EnumerateDirectories(library).Any(game => File.Exists(Path.Combine(game, Manifest)))
                : IsThereOrUnknown(library);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static ScannedGame? ReadManifest(XElement manifest, string folderName)
    {
        // The first one is the game; the rest are its trials and extras.
        var id = manifest.Descendants("contentIDs").Elements("contentID").Select(e => e.Value.Trim()).FirstOrDefault(v => v.Length > 0);
        if (id is null) return null;

        // In English, the language in which Steam is searched.
        var title = manifest.Descendants("gameTitle")
            .OrderByDescending(e => e.Attribute("locale")?.Value == "en_US")
            .Select(e => NameMatcher.WithoutMarks(e.Value))
            .FirstOrDefault(v => v.Length > 0);
        return new ScannedGame(id, title ?? NameOf(folderName), $"origin2://game/launch?offerIds={Uri.EscapeDataString(id)}", null)
        {
            FolderName = folderName
        };
    }

    private static string NameOf(string folder) => NameMatcher.WithoutMarks(folder) is { Length: > 0 } name ? name : folder;
}
