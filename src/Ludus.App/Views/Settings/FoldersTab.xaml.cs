using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.App.Views.Settings;

public partial class FoldersTab : UserControl, ILibraryTab
{
    private readonly FoldersController _folders;

    public FoldersTab(FoldersController folders)
    {
        InitializeComponent();
        _folders = folders;
    }

    private LibraryFolder? Selected => Rows.SelectedItem as LibraryFolder;

    public void Reload()
    {
        var selected = Selected?.Id;
        var folders = _folders.List();
        Rows.ItemsSource = folders;
        Rows.SelectedItem = folders.FirstOrDefault(f => f.Id == selected);
        ShowButtons();
    }

    private void ShowButtons() => EditButton.IsEnabled = DeleteButton.IsEnabled = Selected is not null;

    private void OnSelected(object sender, SelectionChangedEventArgs e) => ShowButtons();

    private void OnAdd(object sender, RoutedEventArgs e) => Choose(null);

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (Selected is { } folder) Choose(folder);
    }

    private void Choose(LibraryFolder? folder)
    {
        var dialog = new OpenFolderDialog { InitialDirectory = folder?.Path ?? "" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) Ask.Tell(this, _folders.Save(folder?.Id, dialog.FolderName));
    }

    private void OnToggle(object sender, RoutedEventArgs e)
    {
        var box = (CheckBox)sender;
        _folders.SetEnabled(((LibraryFolder)box.DataContext).Id, box.IsChecked == true);
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Selected is { } folder && Ask.ToDelete(this, folder.Path)) Ask.Tell(this, _folders.Delete(folder.Id));
    }
}
