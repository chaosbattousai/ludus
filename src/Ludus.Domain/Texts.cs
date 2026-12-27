namespace Ludus.Domain;

/// <summary>The texts of the language in use.</summary>
public class TextCatalog
{
    // Replaced as a whole, because it is read from several threads.
    private volatile IReadOnlyDictionary<string, string>[] _byPriority = [];

    public event Action? Changed;

    /// <param name="fallback">Gives what the language lacks.</param>
    public void Use(Language language, Language fallback)
    {
        _byPriority = [language.Texts, fallback.Texts];
        Changed?.Invoke();
    }

    /// <returns>The key itself when no language has it, so that a mistake is seen and nothing fails.</returns>
    public string Get(string key) => Find(key).FirstOrDefault() ?? key;

    /// <summary>A text with values in place of {0}, {1}...</summary>
    public string Format(string key, params object[] values)
    {
        foreach (var text in Find(key))
        {
            try
            {
                return string.Format(text, values);
            }
            catch (FormatException)
            {
                // Badly translated: the next one may be right.
            }
        }

        return key;
    }

    private IEnumerable<string> Find(string key)
    {
        foreach (var texts in _byPriority)
        {
            if (texts.TryGetValue(key, out var text)) yield return text;
        }
    }
}

/// <summary>The ones of the program, which speaks one language at a time.</summary>
public static class Texts
{
    public static TextCatalog Current { get; } = new();

    public static string Get(string key) => Current.Get(key);

    public static string Format(string key, params object[] values) => Current.Format(key, values);
}
