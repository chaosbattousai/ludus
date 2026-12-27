using System.Text.RegularExpressions;

namespace Ludus.Data.Steam;

/// <summary>Reads Valve's text format, only as deep as the pairs the app needs.</summary>
public static partial class VdfReader
{
    private const string Quoted = """
        "((?:\\.|[^"\\])*)"
        """;

    /// <summary>Every "key" "value" line, keys in lowercase because Steam varies their case.</summary>
    public static IReadOnlyList<(string Key, string Value)> Pairs(string text) =>
        PairPattern().Matches(text)
            .Select(m => (Unescape(m.Groups[1].Value).ToLowerInvariant(), Unescape(m.Groups[2].Value)))
            .ToList();

    /// <summary>False for a file cut short, whose pairs would look like a shorter but valid list.</summary>
    public static bool IsComplete(string text)
    {
        var depth = 0;
        var blocks = 0;
        foreach (var c in QuotedPattern().Replace(text, ""))
        {
            if (c == '"') return false;
            if (c == '{')
            {
                depth++;
                blocks++;
            }
            else if (c == '}' && --depth < 0) return false;
        }

        return depth == 0 && blocks > 0;
    }

    private static string Unescape(string value) => EscapePattern().Replace(value, "$1");

    [GeneratedRegex(Quoted + "[ \\t]+" + Quoted)]
    private static partial Regex PairPattern();

    [GeneratedRegex(Quoted)]
    private static partial Regex QuotedPattern();

    [GeneratedRegex("""\\(["\\])""")]
    private static partial Regex EscapePattern();
}
