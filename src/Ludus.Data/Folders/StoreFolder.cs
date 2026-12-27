using System.Xml;
using System.Xml.Linq;
using Ludus.Domain;

namespace Ludus.Data.Folders;

/// <summary>Reads a folder in which a store keeps each game in its own subfolder, with a file that describes it. Only reads.</summary>
internal static class StoreFolder
{
    /// <param name="descriptor">The XML file that describes a game, relative to its folder. Without it there is no game.</param>
    /// <param name="read">Turns that file and the name of the folder into a game, or null when it is not one.</param>
    public static ScannedLibrary Read(
        string path, IReadOnlyList<Game> known, string descriptor, Func<XElement, string, ScannedGame?> read)
    {
        try
        {
            var games = Directory.GetDirectories(path)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(folder => ReadGame(folder, known, descriptor, read))
                .OfType<ScannedGame>()
                .ToList();
            // A drive that went away in between would look like a folder whose games were deleted.
            if (Directory.Exists(path)) return new ScannedLibrary(path, true, games);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }

        return new ScannedLibrary(path, false, []);
    }

    /// <summary>The folder that holds the one of a game.</summary>
    /// <returns>Null when the game is in the root of a drive, or is one that Steam installed and lists.</returns>
    public static string? LibraryOf(string game)
    {
        var folder = FolderPath.Normalize(game);
        var library = Path.IsPathFullyQualified(folder) ? Path.GetDirectoryName(folder) : null;
        return library is null || FolderPath.AreSame(library, Path.GetPathRoot(library)!) ||
            library.EndsWith(@"\steamapps\common", StringComparison.OrdinalIgnoreCase)
                ? null
                : library;
    }

    /// <summary>The store may be writing the file, and then the usual way of opening it is refused.</summary>
    public static byte[] ReadShared(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static ScannedGame? ReadGame(
        string folder, IReadOnlyList<Game> known, string descriptor, Func<XElement, string, ScannedGame?> read)
    {
        var folderName = Path.GetFileName(folder);
        try
        {
            using var content = new MemoryStream(ReadShared(Path.Combine(folder, descriptor)));
            using var reader = XmlReader.Create(content, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return read(XDocument.Load(reader).Root!, folderName);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
        {
            // The store may be updating it: nothing is known about it now, so what was known stays.
            return known.FirstOrDefault(g => g.IsInstalled && string.Equals(g.FolderName, folderName, StringComparison.OrdinalIgnoreCase))
                is { ExternalId: { } id } game
                ? new ScannedGame(id, game.Name, null, null) { FolderName = folderName }
                : null;
        }
    }
}
