using Ludus.Domain;

namespace Ludus.App.Controllers;

public interface IUpdateView
{
    event Action? UpdateRequested;

    /// <param name="version">Null when there is nothing newer.</param>
    void ShowUpdate(string? version);
}

/// <summary>Tells when there is a newer version and opens its page. It downloads nothing.</summary>
/// <param name="onUi">Runs an action in the thread of the views.</param>
public class UpdateController
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private readonly IUpdateView _view;
    private readonly IReleases _releases;
    private readonly ISettingsRepository _settings;
    private readonly string _current;
    private readonly Action<Action> _onUi;
    private readonly Action<Exception> _logError;
    private Release? _newer;
    private bool _isOn;

    public UpdateController(
        IUpdateView view, IReleases releases, ISettingsRepository settings, string current, Action<Uri> open, Action<Action> onUi, Action<Exception> logError)
    {
        (_view, _releases, _settings, _current, _onUi, _logError) = (view, releases, settings, current, onUi, logError);
        view.UpdateRequested += () =>
        {
            if (_newer is { } newer) open(newer.Page);
        };
    }

    public async Task Run(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do await Check();
            while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException)
        {
            // The app is closing.
        }
    }

    /// <summary>Asks only when the setting was turned on or off.</summary>
    public Task ApplySettings() => _settings.Get().CheckUpdates == _isOn ? Task.CompletedTask : Check();

    public async Task Check()
    {
        try
        {
            _isOn = _settings.Get().CheckUpdates;
            if (!_isOn)
            {
                Show(null);
                return;
            }

            // Without an answer, what was known is still true.
            if (await _releases.GetLatest(CancellationToken.None) is not { } latest || !_settings.Get().CheckUpdates) return;
            Show(ReleaseVersion.IsNewer(latest.Version, _current) ? latest : null);
        }
        catch (Exception ex)
        {
            _logError(ex);
        }
    }

    private void Show(Release? newer) => _onUi(() =>
    {
        _newer = newer;
        _view.ShowUpdate(newer?.Version);
    });
}
