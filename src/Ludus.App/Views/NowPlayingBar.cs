using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using Ludus.Domain;

namespace Ludus.App.Views;

public partial class BarWindow
{
    private const double NowPlayingStripHeight = 132;
    private const double CompactTitleAndControlsWidth = 108, ExpandedTextAndControlsWidth = 280;
    private const int CoverPixels = 436, BackdropPixels = 24;

    private Game? _nowPlayingGame;
    private string? _coverPath;
    private long _coverRequest;
    private string _elapsed = "";

    /// <summary>Null while the game goes on.</summary>
    private long? _summary;

    public event Action? ModeToggleRequested;
    public event Action? ClockTick;

    public void ShowNowPlaying(Game? game, string? coverPath, bool compact)
    {
        var previous = _nowPlayingGame;
        (_nowPlayingGame, _summary) = (game, null);
        ShowWhetherItEnded();
        var expanded = game is not null && !compact;
        NowPlayingStrip.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        NowPlayingCompact.Visibility = game is not null && compact ? Visibility.Visible : Visibility.Collapsed;

        FitBarRow();
        var title = game?.Name ?? "";
        SetText(CompactGameTitle, title);
        SetText(ExpandedGameTitle, title);
        AutomationProperties.SetName(CompactGameTitle, title);
        ShowNowPlayingTotal();

        if ((previous is null) != (game is null))
        {
            if (game is null) ShowTime();
            else _clock.Interval = TimeSpan.FromSeconds(1);
        }

        if (previous?.Id != game?.Id)
            ShowElapsed(TimeSpan.Zero);

        SetNowPlayingCover(expanded ? coverPath : null, previous?.Id != game?.Id);

        var height = expanded ? BarHeight + NowPlayingStripHeight : BarHeight;
        if (_appBar is not { Area.Width: > 0 }) Height = height;
        _appBar?.SetHeight(height);
    }

    public void ShowSummary(long weekSeconds)
    {
        _summary = weekSeconds;
        ShowWhetherItEnded();
        ShowNowPlayingTotal();
    }

    private void ShowWhetherItEnded()
    {
        var goesOn = _summary is null;
        PlayingHeading.Visibility = CompactDot.Visibility = goesOn ? Visibility.Visible : Visibility.Collapsed;
        EndedHeading.Visibility = goesOn ? Visibility.Collapsed : Visibility.Visible;
    }

    private string WeekText() => _summary is { } week && PlayTime.Exact(week) is { Length: > 0 } time ? Texts.Format("now_playing.week", time) : "";

    public void ShowElapsed(TimeSpan elapsed)
    {
        var hours = elapsed.Ticks / TimeSpan.TicksPerHour;
        var text = FormattableString.Invariant($"{hours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}");
        var widthMayChange = text.Length != _elapsed.Length;
        _elapsed = text;
        if (_summary is null) SetText(CompactElapsed, text);
        SetText(ExpandedElapsed, text);
        if (widthMayChange) FitCompactElapsed();
    }

    private void ShowNowPlayingTotal()
    {
        var played = PlayTime.Text(_nowPlayingGame?.PlaySeconds ?? 0);
        var text = _summary is not null ? WeekText() : played.Length == 0 ? "" : Texts.Format("now_playing.total", played);
        SetText(NowPlayingTotal, text);
        NowPlayingTotal.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        FitCompactElapsed();
    }

    // An edit can replace the bytes without changing the saved file name.
    public void RefreshCustomCover()
    {
        if (_nowPlayingGame?.IsCoverCustom == true && _coverPath is not null)
            SetNowPlayingCover(_coverPath, true);
    }

    private void SetNowPlayingCover(string? path, bool gameChanged)
    {
        if (!gameChanged && _coverPath == path) return;

        _coverPath = path;
        var request = ++_coverRequest;
        NowPlayingCoverBrush.ImageSource = null;
        NowPlayingBackdropBrush.ImageSource = null;
        NowPlayingBanner.Visibility = NowPlayingBackdrop.Visibility = Visibility.Collapsed;

        if (path is not null) _ = LoadNowPlayingCover(path, request);
    }

    private async Task LoadNowPlayingCover(string path, long request)
    {
        var (cover, backdrop) = await Task.Run(() => (CoverImage.Load(path, CoverPixels), CoverImage.Load(path, BackdropPixels))).ConfigureAwait(false);
        await Dispatcher.InvokeAsync(() =>
        {
            if (request != _coverRequest) return;
            NowPlayingCoverBrush.ImageSource = cover;
            NowPlayingBackdropBrush.ImageSource = backdrop;
            FitBanner();
            NowPlayingBackdrop.Visibility = backdrop is null ? Visibility.Collapsed : Visibility.Visible;
        });
    }

    private void OnNowPlayingStripSizeChanged(object sender, SizeChangedEventArgs e) => FitBanner();

    private void FitBanner() => NowPlayingBanner.Visibility =
        NowPlayingCoverBrush.ImageSource is not null && NowPlayingStrip.ActualWidth >= NowPlayingBanner.Width + ExpandedTextAndControlsWidth
            ? Visibility.Visible : Visibility.Collapsed;

    private void OnBarRowSizeChanged(object sender, SizeChangedEventArgs e) => FitBarRow();

    private void FitBarRow()
    {
        // Reserve the arrow and a readable part of the title before fitting the meters.
        var compact = NowPlayingCompact.Visibility == Visibility.Visible;
        GameColumn.MinWidth = compact
            ? NowPlayingCompact.Margin.Left + CompactTitleAndControlsWidth
            : 0;
        MeterBox.MaxWidth = compact
            ? Math.Max(0, BarRow.ActualWidth - GameColumn.MinWidth - ClockPanel.DesiredSize.Width)
            : double.PositiveInfinity;
    }

    private void OnCompactSizeChanged(object sender, SizeChangedEventArgs e) => FitCompactElapsed();

    private void FitCompactElapsed()
    {
        var typeface = new Typeface(CompactElapsed.FontFamily, CompactElapsed.FontStyle, CompactElapsed.FontWeight, CompactElapsed.FontStretch);
        var week = WeekText();
        var full = week.Length == 0 ? _elapsed : $"{_elapsed} · {week}";
        SetText(CompactElapsed, Fits(full) ? full : _elapsed);
        CompactElapsed.Visibility = Fits(_elapsed) ? Visibility.Visible : Visibility.Collapsed;

        bool Fits(string text) => NowPlayingCompact.ActualWidth >= CompactTitleAndControlsWidth +
            new FormattedText(text, CultureInfo.InvariantCulture, CompactElapsed.FlowDirection, typeface,
                CompactElapsed.FontSize, Brushes.Transparent, VisualTreeHelper.GetDpi(CompactElapsed).PixelsPerDip).Width;
    }

    private void OnToggleMode(object sender, RoutedEventArgs e) => ModeToggleRequested?.Invoke();
}
