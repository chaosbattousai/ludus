using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Ludus.App.Controllers;

namespace Ludus.App.Views.Settings;

public partial class SettingsWindow : Window
{
    private readonly PinController _pin;

    public SettingsWindow(
        GamesController games, PlaySessionsController sessions, FoldersController folders, ExclusionsController exclusions, TagsController tags, PlatformsController platforms,
        MetersController meters, GeneralController general, PinController pin)
    {
        Palette.Dress(this);
        InitializeComponent();
        _pin = pin;
        Add(TextExtension.To("app.games"), new GamesTab(games));
        Add(TextExtension.To("tabs.sessions"), new SessionsTab(sessions));
        Add(TextExtension.To("tabs.folders"), new FoldersTab(folders));
        Add(TextExtension.To("tabs.exclusions"), new ExclusionsTab(exclusions));
        Add(TextExtension.To("tabs.tags"), new TagsTab(tags));
        Add(TextExtension.To("tabs.platforms"), new PlatformsTab(platforms));
        Add(TextExtension.To("tabs.meters"), new MetersTab(meters));
        Add(TextExtension.To("tabs.general"), new GeneralTab(general));
        Add(new Binding { Source = "NSFW" }, new NsfwTab(pin, general));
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

    private void Add(Binding title, UserControl content)
    {
        var tab = new TabItem { Content = content };
        tab.SetBinding(HeaderedContentControl.HeaderProperty, title);
        Tabs.Items.Add(tab);
    }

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
