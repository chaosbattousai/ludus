using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class PlatformsTab : UserControl, ILibraryTab
{
    private readonly PlatformsController _platforms;
    private string _shownName = "";

    public PlatformsTab(PlatformsController platforms)
    {
        InitializeComponent();
        _platforms = platforms;
    }

    private Platform? Selected => Rows.SelectedItem as Platform;

    public void Reload()
    {
        var selected = Selected?.Id;
        // A name that nobody touched is read again: it may be in another language now.
        var typed = NameBox.Text == _shownName ? null : NameBox.Text;
        var platforms = _platforms.List();
        Rows.ItemsSource = platforms;
        Rows.SelectedItem = platforms.FirstOrDefault(p => p.Id == selected);
        ShowSelected();
        if (typed is not null && Selected?.Id == selected) NameBox.Text = typed;
    }

    private void ShowSelected()
    {
        NameBox.Text = _shownName = Selected?.Title ?? "";
        RenameButton.IsEnabled = DeleteButton.IsEnabled = Selected is not null;
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e) => ShowSelected();

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        var error = _platforms.Save(null, NameBox.Text);
        Ask.Tell(this, error);
        if (error is not null) return;
        Rows.SelectedItem = null;
        NameBox.Clear();
    }

    private void OnRename(object sender, RoutedEventArgs e)
    {
        if (Selected is { } platform) Ask.Tell(this, _platforms.Save(platform.Id, NameBox.Text));
    }

    private void OnToggle(object sender, RoutedEventArgs e)
    {
        var box = (CheckBox)sender;
        _platforms.SetEnabled(((Platform)box.DataContext).Id, box.IsChecked == true);
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Selected is { } platform && Ask.ToDelete(this, platform.Title)) Ask.Tell(this, _platforms.Delete(platform.Id));
    }
}
