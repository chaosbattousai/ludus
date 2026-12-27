using Ludus.Domain;

namespace Ludus.Data;

/// <summary>Keeps the covers in the app's own folder, so they survive Steam clearing its cache.</summary>
public class CoverFiles(string folder, Func<string?> steamPath) : ICoverFiles
{
    internal const int MaxBytes = 10 * 1024 * 1024;

    private static readonly string[] LocalNames = ["header.jpg", "library_header.jpg"];

    public string? CopyFromSteam(long gameId, string appId)
    {
        if (steamPath() is not { Length: > 0 } steam) return null;

        var cache = Path.Combine(steam, "appcache", "librarycache", appId);
        try
        {
            return LocalNames
                .SelectMany(name => Directory.EnumerateFiles(cache, name, SearchOption.AllDirectories))
                .Select(path => Import(gameId, path))
                .FirstOrDefault(file => file is not null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public string? Import(long gameId, string path)
    {
        try
        {
            // Measured before reading, so a huge file is never loaded.
            return new FileInfo(path).Length <= MaxBytes ? Save(gameId, File.ReadAllBytes(path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public string? Save(long gameId, byte[] image)
    {
        // Checked by content: a captive portal answers 200 with a web page.
        var extension = ImageFormat.ExtensionOf(image);
        if (extension is null || image.Length > MaxBytes) return null;

        var file = gameId + extension;
        try
        {
            Directory.CreateDirectory(folder);
            // Written aside and moved, so a cover is never left half written.
            var temporary = PathOf(file + ".tmp");
            File.WriteAllBytes(temporary, image);
            File.Move(temporary, PathOf(file), true);
            Delete(gameId + (extension == ".jpg" ? ".png" : ".jpg"));
            return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public string PathOf(string file) => Path.Combine(folder, file);

    /// <summary>A file that cannot be removed now is only an unused leftover.</summary>
    public void Delete(string file)
    {
        try
        {
            File.Delete(PathOf(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
