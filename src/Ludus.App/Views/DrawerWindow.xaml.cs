using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Ludus.App.Controllers;
using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Views;

public partial class DrawerWindow : Window, IDrawerView
{
    private const double CoverRatio = 215.0 / 460, TileMargin = 14, PanelEdge = 20, ScrollBarWidth = 6, HeaderHeight = 52, FiltersHeight = 40;

    private readonly Dictionary<string, ImageSource?> _covers = [];
    private CancellationTokenSource _loading = new();
    private PixelRect _bar;
    private int _screenBottom, _columns, _coverPixels;
    private double _tileHeight, _scale;
    private Game? _pick;
    private int _framesToReveal;
    private TimeSpan _lastFrame;
    private long _lostFocusAt = long.MinValue / 2;

    public DrawerWindow() => InitializeComponent();

    public event Action<Game>? GameChosen;
    public event Action<Game>? HideRequested;
    public event Action<Game>? MarkRequested;
    public event Action<Game>? EditRequested;
    public event Action<Game>? FavoriteRequested;
    public event Action? FavoritesFilterRequested;
    public event Action<GameOrder>? OrderRequested;
    public event Action? RandomRequested;
    public event Action<Game>? PickAccepted;
    public event Action? FiltersCleared;
    public event Action? QueryChanged;
    public event Action? NsfwRequested;
    public event Action? NsfwDismissed;
    public event Action<string>? PinEntered;
    public event Action? Dismissed;

    public string Query => SearchBox.Text;

    public bool IsOpen => IsVisible;

    public bool JustLostFocus => Environment.TickCount64 - _lostFocusAt < 250;

    public void Open(PixelRect bar, int columns, int total)
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        Native.MakeToolWindow(handle, neverActivate: false);
        // On its monitor first, so that the scale is the one of that monitor.
        Native.Move(handle, new PixelRect(bar.Left, bar.Bottom, bar.Left + 100, bar.Bottom + 100));

        (_bar, _columns) = (bar, columns);
        _screenBottom = Monitors.List().FirstOrDefault(m => m.Bounds.Left == bar.Left && m.Bounds.Top <= bar.Top && m.Bounds.Bottom > bar.Top)
            ?.Bounds.Bottom ?? bar.Bottom + bar.Width;
        _scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var tileWidth = (bar.Width / _scale - PanelEdge - ScrollBarWidth) / columns - TileMargin;
        // Whole pixels, as it is drawn: the difference adds up with the rows and would bring out the scroll bar.
        _tileHeight = Math.Ceiling(tileWidth * CoverRatio * _scale) / _scale;
        _coverPixels = (int)Math.Ceiling(tileWidth * _scale);
        Tiles.Tag = columns;
        (PickFace.Width, PickFace.Height) = (tileWidth, _tileHeight);

        var height = HeightFor(total);
        Slide.BeginAnimation(TranslateTransform.YProperty, null);
        Slide.Y = -height;
        Native.Cloak(handle, true);
        Show();
        Resize(height);
        Activate();
        SearchBox.Focus();
        (_framesToReveal, _lastFrame) = (3, TimeSpan.Zero);
        CompositionTarget.Rendering -= OnFrame;
        CompositionTarget.Rendering += OnFrame;
    }

    /// <summary>
    /// Windows shows the last picture of a window until there is a new one, and here that may be the NSFW list. So it
    /// is only revealed once new frames have replaced it.
    /// </summary>
    private void OnFrame(object? sender, EventArgs e)
    {
        // The event may come more than once for the same frame.
        var frame = ((RenderingEventArgs)e).RenderingTime;
        if (frame == _lastFrame) return;
        _lastFrame = frame;
        if (--_framesToReveal > 0) return;

        CompositionTarget.Rendering -= OnFrame;
        Native.Cloak(new WindowInteropHelper(this).Handle, false);
        Slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Slide.Y, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
    }

    public void ShowGames(IReadOnlyList<DrawerItem> games, int total)
    {
        Resize(HeightFor(total));
        var tiles = games.Select(g => new GameTile(g, _tileHeight)).ToList();
        foreach (var tile in tiles.Where(t => t.CoverPath is not null))
        {
            if (_covers.TryGetValue(tile.CoverPath!, out var cover)) tile.Cover = cover;
        }

        Tiles.ItemsSource = tiles;
        Empty.Visibility = tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.Visibility = total > 0 ? Visibility.Visible : Visibility.Collapsed;
        RandomButton.IsEnabled = tiles.Count > 0;
        _ = LoadCovers(tiles);
    }

    public void ShowTools(DrawerTools tools)
    {
        FiltersRow.Visibility = tools.HasFavorites ? Visibility.Visible : Visibility.Collapsed;
        FavoritesFilter.IsChecked = tools.OnlyFavorites;
        OrderText.Text = tools.Order == GameOrder.Name ? Texts.Get("drawer.order_name") : Texts.Get("drawer.order_last_played");
    }

    public void ShowPick(DrawerItem item, bool hasOthers)
    {
        var wasOpen = _pick is not null;
        PinPanel.Visibility = Visibility.Collapsed;
        PinBox.Clear();
        AnotherButton.IsEnabled = hasOthers;
        _pick = item.Game;
        PickName.Text = item.Game.Name;
        PickCover.ImageSource = null;
        // Hidden and not collapsed: it keeps its place in the list.
        Scroller.Visibility = Visibility.Hidden;
        PickPanel.Visibility = Visibility.Visible;
        // After "another" the focus stays there, or a second Enter would start the game.
        if (!wasOpen || !hasOthers) PlayButton.Focus();
        if (item.CoverPath is { } path) _ = ShowPickCover(item.Game, path);
    }

    private async Task ShowPickCover(Game game, string path)
    {
        if (!_covers.TryGetValue(path, out var cover)) cover = await Task.Run(() => CoverImage.Load(path, _coverPixels));
        if (_pick == game) PickCover.ImageSource = cover;
    }

    public void ClosePick()
    {
        if (_pick is null) return;
        _pick = null;
        PickName.Text = "";
        PickCover.ImageSource = null;
        PickPanel.Visibility = Visibility.Collapsed;
        Scroller.Visibility = Visibility.Visible;
        SearchBox.Focus();
    }

    public void AskPin(PinPrompt prompt)
    {
        // Closing it later would take the focus away in the middle of the PIN.
        ClosePick();
        PinLabel.Text = prompt switch { PinPrompt.New => Texts.Get("pin.new"), PinPrompt.Repeat => Texts.Get("pin.repeat"), _ => "PIN" };
        PinError.Text = "";
        PinBox.Clear();
        PinPanel.Visibility = Visibility.Visible;
        PinBox.Focus();
    }

    public void ShowPinError(string message)
    {
        PinError.Text = message;
        PinBox.Clear();
    }

    public void ShowNsfwState(bool isOn)
    {
        ClosePick();
        PinPanel.Visibility = Visibility.Collapsed;
        PinBox.Clear();
        NsfwSwitch.IsChecked = isOn;
        Scroller.ScrollToTop();
        SearchBox.Focus();
    }

    public void ShowError(string message) => MessageBox.Show(message, Texts.Get("app.games"), MessageBoxButton.OK, MessageBoxImage.Warning);

    public void ShowBusy(bool isBusy) => Busy.Show(isBusy);

    public void Dismiss()
    {
        if (!IsVisible) return;
        CompositionTarget.Rendering -= OnFrame;
        Hide();
        // Everything is forgotten on close: the text, the open lock and the covers in memory.
        _loading.Cancel();
        _covers.Clear();
        Tiles.ItemsSource = null;
        ShowBusy(false);
        ShowNsfwState(false);
        SearchBox.Clear();
        Dismissed?.Invoke();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (!IsVisible) return;
        Dismiss();
        _lostFocusAt = Environment.TickCount64;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape) return;
        if (PinPanel.IsVisible) ShowNsfwState(false);
        else if (_pick is not null) ClosePick();
        else Dismiss();
        e.Handled = true;
    }

    /// <summary>As tall as the games need, up to the bottom of the screen.</summary>
    private double HeightFor(int total)
    {
        var filters = FiltersRow.Visibility == Visibility.Visible ? FiltersHeight : 0;
        var rows = Math.Max(1, (total + _columns - 1) / _columns);
        return Math.Min(rows * (_tileHeight + TileMargin) + PanelEdge + HeaderHeight + filters, (_screenBottom - _bar.Bottom) / _scale);
    }

    private void Resize(double height) =>
        Native.Move(new WindowInteropHelper(this).Handle, _bar with { Top = _bar.Bottom, Bottom = _bar.Bottom + (int)Math.Ceiling(height * _scale) });

    /// <summary>Decodes away from this thread, so opening never waits for the images.</summary>
    private async Task LoadCovers(IReadOnlyList<GameTile> tiles)
    {
        _loading.Cancel();
        var loading = _loading = new CancellationTokenSource();
        foreach (var tile in tiles)
        {
            if (tile.CoverPath is not { } path || _covers.ContainsKey(path)) continue;
            var cover = await Task.Run(() => CoverImage.Load(path, _coverPixels));
            if (loading.IsCancellationRequested) return;
            _covers[path] = tile.Cover = cover;
        }
    }

    private static Game GameOf(object sender) => ((GameTile)((FrameworkElement)sender).DataContext).Game;

    private void OnQuery(object sender, TextChangedEventArgs e)
    {
        if (!IsVisible) return;
        ClosePick();
        Scroller.ScrollToTop();
        QueryChanged?.Invoke();
    }

    private void OnNsfw(object sender, RoutedEventArgs e)
    {
        if (NsfwSwitch.IsChecked != true)
        {
            NsfwDismissed?.Invoke();
            return;
        }

        // It stays off until the PIN is accepted.
        NsfwSwitch.IsChecked = false;
        NsfwRequested?.Invoke();
    }

    private void OnPinText(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsAsciiDigit);

    private void OnPinKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || PinBox.Password.Length == 0) return;
        e.Handled = true;
        PinEntered?.Invoke(PinBox.Password);
    }

    private void OnGame(object sender, RoutedEventArgs e) => GameChosen?.Invoke(GameOf(sender));

    private void OnPlayPick(object sender, RoutedEventArgs e)
    {
        if (_pick is { } game) PickAccepted?.Invoke(game);
    }

    private void OnClosePick(object sender, RoutedEventArgs e) => ClosePick();

    private void OnClearFilters(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        FiltersCleared?.Invoke();
        SearchBox.Focus();
    }

    private void OnRandom(object sender, RoutedEventArgs e) => RandomRequested?.Invoke();

    private void OnFavoritesFilter(object sender, RoutedEventArgs e)
    {
        ClosePick();
        Scroller.ScrollToTop();
        FavoritesFilterRequested?.Invoke();
    }

    private void OnOrderMenu(object sender, RoutedEventArgs e)
    {
        var menu = OrderButton.ContextMenu!;
        (menu.PlacementTarget, menu.Placement, menu.IsOpen) = (OrderButton, PlacementMode.Bottom, true);
    }

    private void OnOrderByLastPlayed(object sender, RoutedEventArgs e) => Sort(GameOrder.LastPlayed);

    private void OnOrderByName(object sender, RoutedEventArgs e) => Sort(GameOrder.Name);

    private void Sort(GameOrder order)
    {
        ClosePick();
        Scroller.ScrollToTop();
        OrderRequested?.Invoke(order);
    }

    private void OnFavorite(object sender, RoutedEventArgs e) => FavoriteRequested?.Invoke(GameOf(sender));

    private void OnHide(object sender, RoutedEventArgs e) => HideRequested?.Invoke(GameOf(sender));

    private void OnMark(object sender, RoutedEventArgs e) => MarkRequested?.Invoke(GameOf(sender));

    private void OnEdit(object sender, RoutedEventArgs e) => EditRequested?.Invoke(GameOf(sender));
}
