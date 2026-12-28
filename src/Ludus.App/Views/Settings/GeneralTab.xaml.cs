using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Ludus.App.Controllers;
using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class GeneralTab : UserControl, ITab
{
    private readonly GeneralController _general;
    private string? _shownMonitor;
    private string? _shownLanguage;

    // A box cannot tell a null value from nothing selected.
    private const string LikeWindows = "";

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
        LanguageBox.ItemsSource = _general.Languages.Select(l => new Choice(l.Code, l.Name))
            .Prepend(new Choice(LikeWindows, Texts.Get("general.same_as_windows")))
            .ToList();
        _shownLanguage = _general.Languages.FirstOrDefault(l => Languages.AreSame(l.Code, settings.Language))?.Code ?? LikeWindows;
        LanguageBox.SelectedValue = _shownLanguage;
        ThemeBox.ItemsSource = new[]
        {
            new Choice(LikeWindows, Texts.Get("general.same_as_windows")),
            new Choice(nameof(Theme.Light), Texts.Get("general.theme_light")),
            new Choice(nameof(Theme.Dark), Texts.Get("general.theme_dark"))
        };
        ThemeBox.SelectedValue = settings.Theme?.ToString() ?? LikeWindows;
        ColumnsBox.Text = settings.Columns.ToString();
        IntervalBox.Text = settings.MeterIntervalSeconds.ToString();
        TagLimitBox.Text = settings.SteamTagLimit.ToString();
        SummaryBox.Text = settings.SummarySeconds.ToString();
        StartupBox.IsChecked = settings.StartWithWindows;
        CloseStoreBox.IsChecked = settings.CloseStoreWindow;
        UpdatesBox.IsChecked = settings.CheckUpdates;
        ErrorText.Text = "";
    }

    private void OnSave(object sender, RoutedEventArgs e) => Show(_general.Save(_general.Get() with
    {
        MonitorId = GeneralController.ChoiceToSave(_general.Get().MonitorId, _shownMonitor, MonitorBox.SelectedValue as string),
        Columns = Number(ColumnsBox),
        MeterIntervalSeconds = Number(IntervalBox),
        SteamTagLimit = Number(TagLimitBox),
        SummarySeconds = Number(SummaryBox),
        StartWithWindows = StartupBox.IsChecked == true,
        CloseStoreWindow = CloseStoreBox.IsChecked == true,
        CheckUpdates = UpdatesBox.IsChecked == true,
        Language = GeneralController.ChoiceToSave(_general.Get().Language, _shownLanguage, LanguageBox.SelectedValue as string) is { Length: > 0 } language ? language : null,
        Theme = Enum.TryParse<Theme>(ThemeBox.SelectedValue as string, out var theme) ? theme : null
    }));

    private void OnRestore(object sender, RoutedEventArgs e) => Show(_general.Restore());

    /// <summary>A closed list would change what is chosen while the user only wants to move down the tab.</summary>
    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Source is not ComboBox { IsDropDownOpen: false }) return;
        e.Handled = true;
        ((UIElement)sender).RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
    }

    private void Show(string? error)
    {
        if (error is null) Reload();
        else ErrorText.Text = error;
    }

    /// <summary>What is not a number is out of every range, and gets its message.</summary>
    internal static int Number(TextBox box) => int.TryParse(box.Text, out var value) ? value : -1;

    private sealed record Choice(string Id, string Name);
}
