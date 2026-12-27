namespace Ludus.Domain;

/// <param name="Code">As Windows writes it: es, or pt-BR.</param>
/// <param name="Name">How the language calls itself.</param>
/// <param name="Texts">By key. What is missing is shown in <see cref="Languages.Fallback"/>.</param>
public record Language(string Code, string Name, IReadOnlyDictionary<string, string> Texts);

public static class Languages
{
    /// <summary>The one that always has every text.</summary>
    public const string Fallback = "en";

    /// <param name="saved">The one that the user chose, or null to follow Windows.</param>
    /// <param name="windows">The code of the language of Windows.</param>
    public static Language Choose(IReadOnlyList<Language> available, string? saved, string windows) =>
        available.FirstOrDefault(l => AreSame(l.Code, saved))
        ?? available.FirstOrDefault(l => AreSame(l.Code, windows))
        ?? available.FirstOrDefault(l => AreSame(l.Code, WithoutCountry(windows)))
        ?? available.FirstOrDefault(l => AreSame(WithoutCountry(l.Code), WithoutCountry(windows)))
        ?? available.First(l => AreSame(l.Code, Fallback));

    public static bool AreSame(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string WithoutCountry(string code) => code.Split('-')[0];
}
