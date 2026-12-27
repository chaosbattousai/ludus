namespace Ludus.Domain;

/// <summary>What a report of a problem needs to know about this copy of the program.</summary>
public record AboutInfo(string Version, string? Commit, string DotNet, string Windows)
{
    public const string Name = "Ludus";
    public static readonly Uri Site = new("https://github.com/chaosbattousai/ludus");
    public static readonly Uri License = new(Site + "/blob/main/LICENSE");
    public static readonly Uri ThirdParties = new(Site + "/blob/main/THIRD_PARTY_NOTICES.md");

    /// <param name="build">The version as the compiler writes it, with the whole commit after a plus sign.</param>
    public static AboutInfo Of(string build, string dotNet, string windows)
    {
        var parts = build.Split('+', 2);
        var commit = parts.Length == 2 && parts[1] != "" ? parts[1][..Math.Min(7, parts[1].Length)] : null;
        return new AboutInfo(parts[0], commit, dotNet, windows);
    }

    public string ToText()
    {
        List<string> lines = [Name, $"{Texts.Get("about.version")}: {Version}"];
        if (Commit is not null) lines.Add($"Commit: {Commit}");
        lines.Add($".NET: {DotNet}");
        lines.Add($"Windows: {Windows}");
        return string.Join(Environment.NewLine, lines);
    }
}
