using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;

namespace Ludus.App.Views.Settings;

public partial class SettingsWindow : Window
{
    private readonly PinController _pin;

    public SettingsWindow(
        GamesController games, FoldersController folders, ExclusionsController exclusions, PlatformsController platforms,
        MetersController meters, GeneralController general, PinController pin)
    {
        DarkTheme.Apply(this);
        InitializeComponent();
        _pin = pin;
        Add("Juegos", new GamesTab(games));
        Add("Carpetas", new FoldersTab(folders));
        Add("Exclusiones", new ExclusionsTab(exclusions));
        Add("Plataformas", new PlatformsTab(platforms));
        Add("Indicadores", new MetersTab(meters));
        Add("General", new GeneralTab(general));
        Add("NSFW", new NsfwTab(pin, general));
        Tabs.SelectedIndex = 0;

        games.Changed += ReloadLibrary;
        folders.Changed += ReloadLibrary;
        exclusions.Changed += ReloadLibrary;
        platforms.Changed += ReloadLibrary;
    }

    protected override void OnClosed(EventArgs e)
    {
        _pin.Lock();
        base.OnClosed(e);
    }

    private void Add(string title, UserControl content) => Tabs.Items.Add(new TabItem { Header = title, Content = content });

    /// <summary>For changes that come from elsewhere: a mark made in the drawer must take its name off this list too.</summary>
    public void ReloadLibrary()
    {
        if (IsLoaded) ((Tabs.SelectedItem as TabItem)?.Content as ILibraryTab)?.Reload();
    }

    private void OnTabChanged(object sender, SelectionChangedEventArgs e)
    {
        // Lists inside the tabs raise the same event, and it bubbles up to here.
        if (e.OriginalSource == Tabs) ((Tabs.SelectedItem as TabItem)?.Content as ITab)?.Reload();
    }
}
