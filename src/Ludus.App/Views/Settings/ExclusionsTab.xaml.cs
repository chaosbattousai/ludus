using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class ExclusionsTab : UserControl, ITab
{
    private readonly ExclusionsController _exclusions;

    public ExclusionsTab(ExclusionsController exclusions)
    {
        InitializeComponent();
        _exclusions = exclusions;
    }

    private ExcludedProgram? Selected => Rows.SelectedItem as ExcludedProgram;

    public void Reload()
    {
        var selected = Selected?.Id;
        var items = _exclusions.List();
        Rows.ItemsSource = items;
        Rows.SelectedItem = items.FirstOrDefault(e => e.Id == selected);
        ShowSelected();
    }

    private void ShowSelected()
    {
        ExcludedBox.Text = Selected?.Text ?? "";
        EditButton.IsEnabled = DeleteButton.IsEnabled = Selected is not null;
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e) => ShowSelected();

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        if (Save(null, ExcludedBox.Text)) Rows.SelectedItem = null;
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (Selected is { } excluded) Save(excluded.Id, ExcludedBox.Text);
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } excluded || !Ask.ToDelete(this, excluded.Text)) return;
        _exclusions.Delete(excluded.Id);
        Reload();
    }

    private bool Save(long? id, string text)
    {
        var error = _exclusions.Save(id, text);
        Ask.Tell(this, error);
        if (error is null) Reload();
        return error is null;
    }
}
