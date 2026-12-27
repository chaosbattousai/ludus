using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.App.Interop;

namespace Ludus.App.Views.Settings;

public partial class GeneralTab : UserControl, ITab
{
    private readonly GeneralController _general;
    private string? _shownMonitor;

    public GeneralTab(GeneralController general)
    {
        InitializeComponent();
        _general = general;
    }

    public void Reload()
    {
        var settings = _general.Get();
        var monitors = Monitors.List();
        MonitorBox.ItemsSource = monitors
            .Select(m => new Choice(m.Id, $"{m.Name} ({m.Bounds.Width} x {m.Bounds.Height})"))
            .ToList();
        _shownMonitor = MonitorChoice.Choose(monitors, settings.MonitorId)?.Id;
        MonitorBox.SelectedValue = _shownMonitor;
        ColumnsBox.Text = settings.Columns.ToString();
        IntervalBox.Text = settings.MeterIntervalSeconds.ToString();
        StartupBox.IsChecked = settings.StartWithWindows;
        CloseStoreBox.IsChecked = settings.CloseStoreWindow;
        ErrorText.Text = "";
    }

    private void OnSave(object sender, RoutedEventArgs e) => Show(_general.Save(_general.Get() with
    {
        MonitorId = GeneralController.MonitorToSave(_general.Get().MonitorId, _shownMonitor, MonitorBox.SelectedValue as string),
        Columns = Number(ColumnsBox),
        MeterIntervalSeconds = Number(IntervalBox),
        StartWithWindows = StartupBox.IsChecked == true,
        CloseStoreWindow = CloseStoreBox.IsChecked == true
    }));

    private void OnRestore(object sender, RoutedEventArgs e) => Show(_general.Restore());

    private void Show(string? error)
    {
        if (error is null) Reload();
        else ErrorText.Text = error;
    }

    /// <summary>What is not a number is out of every range, and gets its message.</summary>
    internal static int Number(TextBox box) => int.TryParse(box.Text, out var value) ? value : -1;

    private sealed record Choice(string Id, string Name);
}
