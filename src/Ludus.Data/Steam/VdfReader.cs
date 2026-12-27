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

    /// <summary>The blocks right inside the one of that path, each with its own pairs, keys in lowercase.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyDictionary<string, string> Values)> Blocks(string text, params string[] path)
    {
        List<(string, IReadOnlyDictionary<string, string>)> found = [];
        List<string> open = [];
        Dictionary<string, string>? values = null;
        string? key = null;
        foreach (Match token in TokenPattern().Matches(text))
        {
            switch (token.Value)
            {
                case "{":
                    open.Add(key ?? "");
                    key = null;
                    if (open.Count == path.Length + 1 && open.Take(path.Length).SequenceEqual(path, StringComparer.OrdinalIgnoreCase))
                    {
                        values = [];
                        found.Add((open[^1], values));
                    }

                    break;
                case "}":
                    if (open.Count == path.Length + 1) values = null;
                    if (open.Count > 0) open.RemoveAt(open.Count - 1);
                    key = null;
                    break;
                default:
                    var word = Unescape(token.Groups[1].Value);
                    if (key is null)
                    {
                        key = word;
                        break;
                    }

                    if (open.Count == path.Length + 1 && values is not null) values[key.ToLowerInvariant()] = word;
                    key = null;
                    break;
            }
        }

        return found;
    }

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

    [GeneratedRegex(Quoted + "|[{}]")]
    private static partial Regex TokenPattern();

    [GeneratedRegex(Quoted)]
    private static partial Regex QuotedPattern();

    [GeneratedRegex("""\\(["\\])""")]
    private static partial Regex EscapePattern();
}
