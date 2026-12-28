using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Ludus.App.Controllers;
using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Views;

public partial class BarWindow : Window, IBarView, INowPlayingView, IUpdateView
{
    private const double BarHeight = 48;
    private const int TimeChange = 0x001E, PowerBroadcast = 0x0218;

    private readonly DispatcherTimer _clock = new();
    private AppBar? _appBar;
    private IntPtr _frontBefore;
    private long _clockMinute;
    private string? _newVersion;

    public BarWindow()
    {
        InitializeComponent();
        _clock.Tick += OnClockTick;
        Loaded += (_, _) =>
        {
            Texts.Current.Changed += OnLanguageChanged;
            OnLanguageChanged();
        };
        Unloaded += (_, _) => Texts.Current.Changed -= OnLanguageChanged;
        ShowTime();
        _clock.Start();
    }

    public event Action? GamesRequested;
    public event Action? SettingsRequested;
    public event Action? AboutRequested;
    public event Action? ExitRequested;

    private IntPtr Handle => new WindowInteropHelper(this).Handle;

    public PixelRect Area => _appBar?.Area ?? default;

    public void Show(string? monitorId)
    {
        if (_appBar is null) Show();
        _appBar!.Place(() => MonitorChoice.Choose(Monitors.List(), monitorId));
    }

    /// <summary>Touches only the texts that changed, because this runs all day.</summary>
    public void ShowMeters(IReadOnlyList<(string Label, string Text)> meters)
    {
        while (MetersPanel.Children.Count > meters.Count) MetersPanel.Children.RemoveAt(meters.Count);
        while (MetersPanel.Children.Count < meters.Count) MetersPanel.Children.Add(NewMeter());
        for (var i = 0; i < meters.Count; i++)
        {
            var parts = ((StackPanel)MetersPanel.Children[i]).Children;
            SetText((TextBlock)parts[0], meters[i].Label);
            SetText((TextBlock)parts[1], meters[i].Text);
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = (HwndSource)PresentationSource.FromVisual(this);
        Native.MakeToolWindow(source.Handle, neverActivate: true);
        source.AddHook(OnMessage);
        // A few small texts cost the same drawn here, and the graphics card stays free for the game.
        source.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
        _appBar = new AppBar(source, Height);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _clock.Stop();
        _coverRequest++;
        _appBar?.Dispose();
        base.OnClosing(e);
    }

    private static StackPanel NewMeter()
    {
        var label = new TextBlock { Margin = new Thickness(0, 0, 6, 0) };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Ludus.MeterLabel");
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 0), Children = { label, new TextBlock() }
        };
    }

    private static void SetText(TextBlock block, string text)
    {
        if (block.Text != text) block.Text = text;
    }

    public event Action? UpdateRequested;

    public void ShowUpdate(string? version)
    {
        _newVersion = version;
        UpdateDot.Visibility = UpdateItem.Visibility = version is null ? Visibility.Collapsed : Visibility.Visible;
        UpdateItem.Header = version is null ? "" : Texts.Format("bar.new_version", version);
    }

    private void OnUpdate(object sender, RoutedEventArgs e) => UpdateRequested?.Invoke();

    /// <summary>What is written with values, which no binding brings up to date.</summary>
    private void OnLanguageChanged()
    {
        ShowNowPlayingTotal();
        ShowUpdate(_newVersion);
    }

    private void OnClockTick(object? sender, EventArgs e)
    {
        ShowTime();
        if (_nowPlayingGame is not null) ClockTick?.Invoke();
    }

    /// <summary>Draws the time in the formats of Windows.</summary>
    private void ShowTime(bool force = false)
    {
        var now = DateTime.Now;
        var minute = now.Ticks / TimeSpan.TicksPerMinute;
        if (force || minute != _clockMinute)
        {
            _clockMinute = minute;
            SetText(TimeText, now.ToString("t", CultureInfo.CurrentCulture));
            SetText(DateText, now.ToString("d", CultureInfo.CurrentCulture));
        }
        if (_nowPlayingGame is null)
            _clock.Interval = TimeSpan.FromMilliseconds(60_050 - now.Second * 1000 - now.Millisecond);
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Waking up, or a new hour set by hand, must not wait for the next minute.
        if (message is TimeChange or PowerBroadcast) ShowTime(force: true);
        return IntPtr.Zero;
    }

    /// <summary>
    /// The bar never has the focus, and a menu without it does not notice Escape nor a click on another program.
    /// </summary>
    private void OnMenuOpening(object sender, ContextMenuEventArgs e)
    {
        _frontBefore = Native.GetForegroundWindow();
        Native.BringToFront(Handle);
    }

    /// <summary>Gives the focus back, unless the user already took it elsewhere.</summary>
    private void OnMenuClosed(object sender, RoutedEventArgs e)
    {
        if (Native.GetForegroundWindow() == Handle) Native.BringToFront(_frontBefore);
    }

    private void OnGames(object sender, RoutedEventArgs e) => GamesRequested?.Invoke();

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnAbout(object sender, RoutedEventArgs e) => AboutRequested?.Invoke();

    private void OnExit(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();
}
