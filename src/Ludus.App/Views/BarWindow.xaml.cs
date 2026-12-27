using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Ludus.App.Controllers;
using Ludus.App.Interop;

namespace Ludus.App.Views;

public partial class BarWindow : Window, IBarView
{
    private const double BarHeight = 48;
    private const int TimeChange = 0x001E, PowerBroadcast = 0x0218;
    private static readonly Brush LabelBrush = Frozen("#A8A8A8");

    private readonly DispatcherTimer _clock = new();
    private AppBar? _appBar;
    private IntPtr _frontBefore;

    public BarWindow()
    {
        InitializeComponent();
        _clock.Tick += (_, _) => ShowTime();
        ShowTime();
        _clock.Start();
    }

    public event Action? GamesRequested;
    public event Action? SettingsRequested;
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
        _appBar = new AppBar(source, BarHeight);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _clock.Stop();
        _appBar?.Dispose();
        base.OnClosing(e);
    }

    private static StackPanel NewMeter() => new()
    {
        Orientation = Orientation.Horizontal,
        Margin = new Thickness(14, 0, 14, 0),
        Children = { new TextBlock { Foreground = LabelBrush, Margin = new Thickness(0, 0, 6, 0) }, new TextBlock() }
    };

    private static void SetText(TextBlock block, string text)
    {
        if (block.Text != text) block.Text = text;
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    /// <summary>Draws the time in the formats of Windows and sleeps until the next minute starts.</summary>
    private void ShowTime()
    {
        var now = DateTime.Now;
        SetText(TimeText, now.ToString("t", CultureInfo.CurrentCulture));
        SetText(DateText, now.ToString("d", CultureInfo.CurrentCulture));
        _clock.Interval = TimeSpan.FromMilliseconds(60_050 - now.Second * 1000 - now.Millisecond);
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Waking up, or a new hour set by hand, must not wait for the next minute.
        if (message is TimeChange or PowerBroadcast) ShowTime();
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

    private void OnExit(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();
}
