using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class SessionsTab : UserControl, ILibraryTab
{
    private readonly PlaySessionsController _sessions;
    private bool _isReloading;
    private int? _wasMinutes;

    public SessionsTab(PlaySessionsController sessions)
    {
        InitializeComponent();
        _sessions = sessions;
    }

    private PlaySession? Selected => (Rows.SelectedItem as Item)?.Row.Session;

    public void Reload()
    {
        var (selected, game) = (Selected?.Id, GameBox.SelectedValue);
        // The form keeps what is typed while its session is still there.
        _isReloading = true;
        Rows.ItemsSource = _sessions.List().Select(r => new Item(r)).ToList();
        Rows.SelectedItem = Rows.Items.Cast<Item>().FirstOrDefault(i => i.Row.Session.Id == selected);
        GameBox.ItemsSource = _sessions.ListGames();
        GameBox.SelectedValue = game;
        _isReloading = false;
        if (selected is not null && Selected is null) ShowSelected();
        EnableButtons();
    }

    private void ShowSelected()
    {
        var session = Selected;
        GameBox.SelectedValue = session?.GameId;
        DayBox.SelectedDate = session?.StartedAt.Date;
        TimeBox.Text = session?.StartedAt.ToString("t", CultureInfo.CurrentCulture) ?? "";
        _wasMinutes = (int?)(session?.Seconds / 60);
        MinutesBox.Text = _wasMinutes?.ToString() ?? "";
        EnableButtons();
    }

    private void EnableButtons() => EditButton.IsEnabled = DeleteButton.IsEnabled = Selected is not null;

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_isReloading) ShowSelected();
    }

    private void OnAdd(object sender, RoutedEventArgs e) => Save(null);

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (Selected is { } session) Save(session.Id);
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Rows.SelectedItem is not Item item || !Ask.ToDelete(this, $"{item.Row.GameName}, {item.Start}")) return;
        _sessions.Delete(item.Row.Session.Id);
        Reload();
    }

    private void Save(long? id)
    {
        var error = _sessions.Save(new SessionDraft(
            id, GameBox.SelectedValue as long?, DayBox.SelectedDate, TimeBox.Text, GeneralTab.Number(MinutesBox), _wasMinutes));
        Ask.Tell(this, error);
        if (error is not null) return;
        Rows.SelectedItem = null;
        Reload();
    }

    private sealed record Item(SessionRow Row)
    {
        public string Start => Row.Session.StartedAt.ToString("g", CultureInfo.CurrentCulture);
        public string Time => PlayTime.Exact(Row.Session.Seconds);
    }
}
