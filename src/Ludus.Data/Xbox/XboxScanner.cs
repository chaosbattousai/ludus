using System.Xml.Linq;
using Ludus.Data.Folders;
using Ludus.Domain;

namespace Ludus.Data.Xbox;

/// <summary>Finds the games installed by the Xbox app on every drive. Only reads.</summary>
/// <param name="drives">The roots of the drives that are present.</param>
public class XboxScanner(Func<IReadOnlyList<string>> drives) : IGameScanner
{
    /// <summary>The file that each game has inside its folder.</summary>
    public const string Manifest = @"Content\appxmanifest.xml";

    public string PlatformCode => Platforms.Xbox;

    public static IReadOnlyList<string> LocalDrives() =>
        DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady).Select(d => d.Name).ToList();

    public ScanOutput Scan(IReadOnlyList<LibraryFolder> known, IReadOnlyList<Game> games)
    {
        var detected = DetectedFolders(known.Where(f => f.IsDetected).Select(f => f.Path).ToList());
        var disabled = known.Where(f => !f.IsEnabled).Select(f => f.Path).ToList();
        var libraries = detected
            .Concat(known.Where(f => f is { IsEnabled: true, IsDetected: false }).Select(f => FolderPath.Normalize(f.Path)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(path => !disabled.Any(d => FolderPath.AreSame(d, path)))
            .Select(path => StoreFolder.Read(path, games, Manifest, ReadManifest))
            .ToList();
        return new ScanOutput(detected, libraries);
    }

    /// <summary>What a drive cannot tell now, because it is missing or its file is in use, stays as it was known.</summary>
    private List<string> DetectedFolders(IReadOnlyList<string> known)
    {
        var folders = new List<string>();
        var answered = new List<string>();
        foreach (var drive in drives())
        {
            try
            {
                if (ReadMarker(drive) is not { } named) continue;
                folders.AddRange(named);
                answered.Add(drive);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        folders.AddRange(known.Where(path => !answered.Any(drive => FolderPath.Contains(drive, path))));
        return folders.Select(FolderPath.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <returns>Null when the drive gives no answer that can be trusted.</returns>
    private static List<string>? ReadMarker(string drive)
    {
        try
        {
            var folders = GamingRoot.Parse(StoreFolder.ReadShared(Path.Combine(drive, GamingRoot.FileName)))?
                .Select(folder => Path.Combine(drive, folder))
                .Where(Directory.Exists)
                .ToList();
            // A drive that went away in between would look like one without the folder.
            return Directory.Exists(drive) ? folders : null;
        }
        catch (FileNotFoundException)
        {
            return [];
        }
    }

    /// <returns>Null for what is not a game, such as an add-on.</returns>
    private static ScannedGame? ReadManifest(XElement package, string folderName)
    {
        var identity = Child(package, "Identity");
        if (identity?.Attribute("Name")?.Value is not { Length: > 0 } name ||
            identity.Attribute("Publisher")?.Value is not { Length: > 0 } publisher ||
            Child(Child(package, "Applications"), "Application")?.Attribute("Id")?.Value is not { Length: > 0 } application)
        {
            return null;
        }

        var title = Child(Child(package, "Properties"), "DisplayName")?.Value.Trim();
        // Some only point to a text kept in the resources of the package.
        var hasTitle = !string.IsNullOrEmpty(title) && !title.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase);
        var family = PackageFamily.NameOf(name, publisher);
        return new ScannedGame(family, hasTitle ? title! : folderName, $@"shell:AppsFolder\{family}!{application}", null)
        {
            FolderName = folderName
        };
    }

    private static XElement? Child(XElement? parent, string name) => parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
}
