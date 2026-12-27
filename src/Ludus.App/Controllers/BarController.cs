using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Controllers;

public interface IBarView
{
    event Action? GamesRequested;
    event Action? SettingsRequested;
    event Action? AboutRequested;
    event Action? ExitRequested;

    /// <summary>Where the bar is, in physical pixels.</summary>
    PixelRect Area { get; }

    /// <summary>Shows the bar, or moves it, to that monitor or to the default one when it is not connected.</summary>
    void Show(string? monitorId);

    void ShowMeters(IReadOnlyList<(string Label, string Text)> meters);
}

/// <summary>Keeps the bar in its place and its meters up to date.</summary>
public class BarController(
    IBarView bar, IMeterReader reader, ISettingsRepository settings, IMeterRepository meters, Action<Exception> logError)
{
    private CancellationTokenSource? _loop;
    private IReadOnlyList<Meter> _meters = meters.List();

    public void Start() => ApplySettings();

    public void Stop() => _loop?.Cancel();

    public void ApplySettings()
    {
        Stop();
        var current = settings.Get();
        _meters = meters.List();
        bar.Show(current.MonitorId);
        _loop = new CancellationTokenSource();
        _ = Run(TimeSpan.FromSeconds(current.MeterIntervalSeconds), _loop.Token);
    }

    internal async Task ReadOnce(CancellationToken stop = default)
    {
        var shown = _meters;
        var codes = shown.Where(m => m.IsEnabled).Select(m => m.Code).ToHashSet();
        try
        {
            var values = codes.Count == 0 ? new MeterValues(null, null, null, null, null, null) : await Task.Run(() => reader.Read(codes), stop);
            if (!stop.IsCancellationRequested) bar.ShowMeters(MeterFormatter.Format(values, shown));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            logError(ex);
        }
    }

    private async Task Run(TimeSpan interval, CancellationToken stop)
    {
        using var timer = new PeriodicTimer(interval);
        try
        {
            do await ReadOnce(stop);
            while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException)
        {
            // The settings changed or the app is closing.
        }
    }
}
