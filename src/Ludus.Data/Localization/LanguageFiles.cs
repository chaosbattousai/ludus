using System.Text.Json;
using Ludus.Domain;

namespace Ludus.Data.Localization;

/// <summary>The languages of the program and the ones that the user adds, each one in a JSON file named by its code.</summary>
/// <param name="folder">Where the user puts them. It may not exist.</param>
public class LanguageFiles(string folder, Action<Exception> logError)
{
    /// <summary>The key with the name of the language.</summary>
    public const string NameKey = "language.name";

    private const string Extension = ".json";

    public IReadOnlyList<Language> List()
    {
        var found = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, texts) in OfTheProgram().Concat(OfTheUser()))
        {
            if (found.TryAdd(code, texts)) continue;
            foreach (var (key, text) in texts) found[code][key] = text;
        }

        return found
            .Select(l => new Language(l.Key, l.Value.GetValueOrDefault(NameKey) ?? l.Key, l.Value))
            .OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static IEnumerable<(string Code, Dictionary<string, string> Texts)> OfTheProgram()
    {
        var assembly = typeof(LanguageFiles).Assembly;
        var prefix = typeof(LanguageFiles).Namespace + ".";
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            yield return (name[prefix.Length..^Extension.Length], Read(stream));
        }
    }

    private List<(string Code, Dictionary<string, string> Texts)> OfTheUser()
    {
        var found = new List<(string, Dictionary<string, string>)>();
        try
        {
            if (!Directory.Exists(folder)) return found;
            foreach (var file in Directory.GetFiles(folder, "*" + Extension))
            {
                try
                {
                    using var stream = File.OpenRead(file);
                    found.Add((Path.GetFileNameWithoutExtension(file), Read(stream)));
                }
                catch (JsonException ex)
                {
                    logError(new LanguageFileException(Path.GetFileName(file), ex));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logError(ex);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logError(ex);
        }

        return found;
    }

    /// <summary>A null text is like one that is missing.</summary>
    private static Dictionary<string, string> Read(Stream stream)
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string?>>(stream) ?? throw new JsonException("There are no texts.");
        return texts.Where(t => t.Value is not null).ToDictionary(t => t.Key, t => t.Value!);
    }
}
