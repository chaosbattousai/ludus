using Ludus.Data.Localization;

namespace Ludus.App;

/// <summary>
/// Keeps unexpected errors in a small file. Only types and stacks: a message may hold a path, and so the name of
/// a NSFW game. The one of a language file is safe, and who translates needs it.
/// </summary>
public class ErrorLog(string path, long maxBytes = 1024 * 1024)
{
    private readonly Lock _lock = new();

    public void Write(Exception exception)
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length > maxBytes) File.Delete(path);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}{Environment.NewLine}{Describe(exception)}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never be what breaks the app.
            }
        }
    }

    private static string Describe(Exception exception)
    {
        var where = exception is LanguageFileException ? $" {exception.Message}" : "";
        var text = $"{exception.GetType().FullName} 0x{exception.HResult:X8}{where}{Environment.NewLine}{exception.StackTrace}{Environment.NewLine}";
        return exception.InnerException is { } inner ? text + "Inner: " + Describe(inner) : text;
    }
}
