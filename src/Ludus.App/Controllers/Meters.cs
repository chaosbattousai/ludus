using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>A value is null when there is nothing to show: no source, or no game running.</summary>
public record MeterValues(
    int? CpuTemperature, int? CpuUsage, int? GpuTemperature, int? GpuUsage, int? RamUsage, int? Fps);

public interface IMeterReader
{
    /// <summary>Reads only the meters asked for; the rest stay null.</summary>
    MeterValues Read(IReadOnlySet<string> codes);
}

public static class MeterFormatter
{
    public static IReadOnlyList<(string Label, string Text)> Format(MeterValues values, IReadOnlyList<Meter> meters) =>
        meters.Where(m => m.IsEnabled)
            .OrderBy(m => m.Position)
            .Select(m => (Label: m.Code.ToUpperInvariant(), Text: Text(m.Code, values)))
            .Where(m => m.Text.Length > 0)
            .ToList();

    private static string Text(string code, MeterValues v) => code switch
    {
        "cpu" => Join(v.CpuTemperature, v.CpuUsage),
        "gpu" => Join(v.GpuTemperature, v.GpuUsage),
        "ram" => Join(null, v.RamUsage),
        "fps" => v.Fps?.ToString() ?? "",
        _ => ""
    };

    private static string Join(int? temperature, int? usage) =>
        string.Join(" | ", new[] { temperature is null ? null : $"{temperature}°", usage is null ? null : $"{usage}%" }.OfType<string>());
}
