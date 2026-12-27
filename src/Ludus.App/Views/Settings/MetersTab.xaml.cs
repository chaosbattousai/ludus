using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class MetersTab : UserControl, ITab
{
    private readonly MetersController _meters;

    public MetersTab(MetersController meters)
    {
        InitializeComponent();
        _meters = meters;
    }

    private Item? Selected => Rows.SelectedItem as Item;

    public void Reload()
    {
        var selected = Selected?.Meter.Id;
        var items = _meters.List().Select(m => new Item(m)).ToList();
        Rows.ItemsSource = items;
        Rows.SelectedItem = items.FirstOrDefault(i => i.Meter.Id == selected);
        ShowButtons();
    }

    private void ShowButtons()
    {
        UpButton.IsEnabled = Rows.SelectedIndex > 0;
        DownButton.IsEnabled = Rows.SelectedIndex >= 0 && Rows.SelectedIndex < Rows.Items.Count - 1;
    }

    private void OnSelected(object sender, SelectionChangedEventArgs e) => ShowButtons();

    private void OnUp(object sender, RoutedEventArgs e) => Move(-1);

    private void OnDown(object sender, RoutedEventArgs e) => Move(1);

    private void Move(int step)
    {
        if (Selected is not { } item) return;
        _meters.Move(item.Meter.Id, step);
        Reload();
    }

    private void OnToggle(object sender, RoutedEventArgs e)
    {
        var box = (CheckBox)sender;
        _meters.SetEnabled(((Item)box.DataContext).Meter.Id, box.IsChecked == true);
        Reload();
    }

    private sealed record Item(Meter Meter)
    {
        public string Name => Meter.Code.ToUpperInvariant();
    }
}
