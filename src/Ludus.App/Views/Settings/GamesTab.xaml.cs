using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

public partial class GamesTab : UserControl, ILibraryTab
{
    private readonly GamesController _games;

    public GamesTab(GamesController games)
    {
        InitializeComponent();
        _games = games;
    }

    private Game? Selected => (Rows.SelectedItem as Item)?.Row.Game;

    public void Reload()
    {
        var selected = Selected?.Id;
        var items = _games.List().Select(r => new Item(r)).ToList();
        Rows.ItemsSource = items;
        Rows.SelectedItem = items.FirstOrDefault(i => i.Row.Game.Id == selected);
        ShowButtons();
    }

    private void ShowButtons() => EditButton.IsEnabled = DeleteButton.IsEnabled = Selected is not null;

    private void OnSelected(object sender, SelectionChangedEventArgs e) => ShowButtons();

    private void OnAdd(object sender, RoutedEventArgs e) => Open(_games.New(), null);

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        if (Selected is { } game) Open(_games.Edit(game), game);
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.OriginalSource is FrameworkElement { DataContext: Item }) OnEdit(sender, e);
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } game) return;
        if (Ask.ToDelete(this, game.Name)) Ask.Tell(this, _games.Delete(game.Id));
    }

    private void Open(GameDraft draft, Game? game) => new GameForm(_games, draft, game) { Owner = Window.GetWindow(this) }.ShowDialog();

    private sealed record Item(GameRow Row)
    {
        public string Time => PlayTime.Text(Row.Game.PlaySeconds);

        public string State => string.Join(", ", States());

        private IEnumerable<string> States()
        {
            if (Row.Game.IsNsfw) yield return "NSFW";
            if (Row.Game.IsHidden) yield return Texts.Get("game.hidden");
            if (!Row.Game.IsInstalled) yield return Texts.Get("game.not_installed");
        }
    }
}
