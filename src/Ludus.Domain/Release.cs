using System.Globalization;
using System.Numerics;

namespace Ludus.Domain;

/// <summary>A published version of the program and the page to get it from.</summary>
public record Release(string Version, Uri Page);

public interface IReleases
{
    /// <returns>Null when there is no answer.</returns>
    Task<Release?> GetLatest(CancellationToken ct);
}

/// <summary>Compares versions as in https://semver.org.</summary>
public static class ReleaseVersion
{
    /// <returns>False also when one of them is not a version.</returns>
    public static bool IsNewer(string candidate, string current) =>
        Parse(candidate) is { } one && Parse(current) is { } other && Compare(one, other) > 0;

    private static (int[] Numbers, string[] Stage)? Parse(string version)
    {
        var parts = version.TrimStart('v').Split('+')[0].Split('-', 2);
        var numbers = parts[0].Split('.').Select(n => int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1).ToArray();
        return numbers.Length == 3 && !numbers.Contains(-1) ? (numbers, parts.Length == 2 ? parts[1].Split('.') : []) : null;
    }

    private static int Compare((int[] Numbers, string[] Stage) one, (int[] Numbers, string[] Stage) other)
    {
        for (var i = 0; i < one.Numbers.Length; i++)
        {
            if (one.Numbers[i] != other.Numbers[i]) return one.Numbers[i].CompareTo(other.Numbers[i]);
        }

        // The final version comes after its alphas and betas.
        if (one.Stage.Length == 0 || other.Stage.Length == 0) return other.Stage.Length.CompareTo(one.Stage.Length);
        for (var i = 0; i < Math.Min(one.Stage.Length, other.Stage.Length); i++)
        {
            if (CompareStage(one.Stage[i], other.Stage[i]) is not 0 and var difference) return difference;
        }

        return one.Stage.Length.CompareTo(other.Stage.Length);
    }

    private static int CompareStage(string one, string other)
    {
        var isNumber = BigInteger.TryParse(one, NumberStyles.None, CultureInfo.InvariantCulture, out var first);
        var isOtherNumber = BigInteger.TryParse(other, NumberStyles.None, CultureInfo.InvariantCulture, out var second);
        return (isNumber, isOtherNumber) switch
        {
            (true, true) => first.CompareTo(second),
            (true, false) => -1,
            (false, true) => 1,
            _ => string.CompareOrdinal(one, other)
        };
    }
}
