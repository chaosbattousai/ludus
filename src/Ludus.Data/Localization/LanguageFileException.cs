using System.Text.Json;

namespace Ludus.Data.Localization;

/// <summary>A language file that cannot be read. Its message goes to the log, so it only says which one and where.</summary>
public class LanguageFileException(string file, JsonException inner) : Exception(Describe(file, inner), inner)
{
    private static string Describe(string file, JsonException inner) =>
        inner.LineNumber is { } fromZero ? $"{file}, line {fromZero + 1}" : file;
}
