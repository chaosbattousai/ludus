using System.Globalization;
using System.Text;

namespace Ludus.Domain;

/// <summary>Picks, among the results of a store, the one that a game name refers to.</summary>
public static class NameMatcher
{
    /// <summary>The same name, or else the first that starts with it as whole words.</summary>
    public static int? BestIndex(string name, IReadOnlyList<string> candidates)
    {
        var wanted = Normalize(name);
        if (wanted.Length == 0) return null;

        var names = candidates.Select(Normalize).ToList();
        var index = names.IndexOf(wanted);
        if (index < 0) index = names.FindIndex(n => n.StartsWith(wanted + ' ', StringComparison.Ordinal));
        return index < 0 ? null : index;
    }

    /// <summary>The name without the signs of its brand, with which no store finds it.</summary>
    public static string WithoutMarks(string name) =>
        string.Join(' ', string.Concat(name.Split('®', '™', '©')).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Lowercase words without accents or symbols. An apostrophe joins its word; other symbols separate.</summary>
    private static string Normalize(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c)) text.Append(char.ToLowerInvariant(c));
            else if (c is not ('\'' or '’') && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) text.Append(' ');
        }

        return string.Join(' ', text.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
