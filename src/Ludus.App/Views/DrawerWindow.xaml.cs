using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Ludus.App.Controllers;
using Ludus.App.Interop;
using Ludus.Domain;

namespace Ludus.App.Views;

public partial class DrawerWindow : Window, IDrawerView
{
    private const double CoverRatio = 215.0 / 460, TileMargin = 14, PanelEdge = 20, ScrollBarWidth = 6, HeaderHeight = 52, FiltersHeight = 40;

    /// <summary>What goes below the cover of the random game: its name, its tags and the buttons, with their margins.</summary>
    private const double PickTextHeight = 150;

    /// <summary>So few pixels that the cover is blurred when it fills the drawer.</summary>
    private const int BackdropPixels = 24;

    private readonly Dictionary<string, ImageSource?> _covers = [];
    private CancellationTokenSource _loading = new();
    private PixelRect _bar;
    private int _screenBottom, _columns, _coverPixels, _total;
    private double _tileWidth, _tileHeight, _scale;
    private MenuItem? _tagMenu;
    private ContextMenu? _openMenu;
    private Game? _menuGame;
    private Game? _tagged;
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
    public event Action<int>? WeekRequested;
    public event Action<Game>? PickAccepted;
    public event Action? FiltersCleared;
    public event Action? AllRequested;
    public event Action<long>? TagFilterRequested;
    public event Action<Game>? TagsRequested;
    public event Action<Game, long, bool>? TagDecided;
    public event Action<Game, string>? TagCreated;
    public event Action? MenuOpened;
    public event Action? MenuClosed;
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
        (_tileWidth, _total) = (tileWidth, total);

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
        _total = total;
        Fit();
        var today = DateTime.Today;
        var tiles = games.Select(g => new GameTile(g, _tileHeight, today)).ToList();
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
        FiltersRow.Visibility = tools.HasFavorites || tools.Tags.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AllFilter.IsChecked = !tools.OnlyFavorites && !tools.Tags.Any(t => t.IsOn);
        FavoritesFilter.Visibility = tools.HasFavorites ? Visibility.Visible : Visibility.Collapsed;
        FavoritesFilter.IsChecked = tools.OnlyFavorites;
        ShowTagFilters(tools.Tags);
        OrderText.Text = tools.Order switch
        {
            GameOrder.Name => Texts.Get("drawer.order_name"),
            GameOrder.PlayTime => Texts.Get("drawer.order_play_time"),
            _ => Texts.Get("drawer.order_last_played")
        };
    }

    private void ShowTagFilters(IReadOnlyList<DrawerTag> tags)
    {
        foreach (var old in TagFilters().ToList()) FiltersRow.Children.Remove(old);
        foreach (var tag in tags)
        {
            var filter = new ToggleButton
            {
                Style = (Style)Resources["Filter"], IsChecked = tag.IsOn, Tag = tag,
                Content = new TextBlock { Text = tag.Title, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }
            };
            AutomationProperties.SetName(filter, tag.Title);
            filter.Click += (_, _) => FilterBy(tag);
            FiltersRow.Children.Insert(FiltersRow.Children.Count - 1, filter);
        }

        // The ones that fit may be the same, and then nothing else says that the active ones changed.
        FiltersRow.InvalidateArrange();
    }

    private IEnumerable<ToggleButton> TagFilters() => FiltersRow.Children.OfType<ToggleButton>().Where(f => f.Tag is DrawerTag);

    private IEnumerable<DrawerTag> TagsThatDoNotFit() => FiltersRow.Children.OfType<ToggleButton>().Skip(FiltersRow.Fitting).Select(f => f.Tag).OfType<DrawerTag>();

    private void OnFiltersArranged() => MoreFilter.IsChecked = TagsThatDoNotFit().Any(t => t.IsOn);

    private void FilterBy(DrawerTag tag)
    {
        ClosePick();
        Scroller.ScrollToTop();
        TagFilterRequested?.Invoke(tag.Id);
    }

    public void ShowTagsOf(Game game, IReadOnlyList<DrawerTag> tags)
    {
        if (_tagMenu is not { } menu) return;
        // The first one creates a tag, and it also makes this a menu that opens.
        while (menu.Items.Count > 1) menu.Items.RemoveAt(1);
        foreach (var tag in tags)
        {
            var item = new MenuItem { Header = tag.Title, IsCheckable = true, IsChecked = tag.IsOn, StaysOpenOnClick = true };
            item.Click += (_, _) => TagDecided?.Invoke(game, tag.Id, item.IsChecked);
            menu.Items.Add(item);
        }
    }

    public void ShowTagError(string message) => TagError.Text = message;

    public void CloseTagName()
    {
        if (_tagged is null) return;
        _tagged = null;
        TagBox.Clear();
        TagError.Text = "";
        TagPanel.Visibility = Visibility.Collapsed;
        SearchBox.Focus();
    }

    internal void AskTagName(Game game)
    {
        ClosePick();
        ClosePin();
        _tagged = game;
        TagBox.Clear();
        TagError.Text = "";
        TagPanel.Visibility = Visibility.Visible;
        // The menu that is closing gives the focus back after this.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => TagBox.Focus());
    }

    private void ClosePin()
    {
        PinPanel.Visibility = Visibility.Collapsed;
        PinBox.Clear();
    }

    public void ShowPick(DrawerItem item, IReadOnlyList<string> tags, bool hasOthers)
    {
        var wasOpen = _pick is not null;
        CloseWeek();
        CloseTagName();
        ClosePin();
        AnotherButton.IsEnabled = hasOthers;
        _pick = item.Game;
        PickName.Text = item.Game.Name;
        PickTags.Text = string.Join(" · ", tags.Prepend(PlayTime.Text(item.Game.PlaySeconds)).Where(t => t.Length > 0));
        PickTags.Visibility = PickTags.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearPickCover();
        Fit();
        // Hidden and not collapsed: it keeps its place in the list.
        Scroller.Visibility = Visibility.Hidden;
        PickPanel.Visibility = Visibility.Visible;
        // After "another" the focus stays there, or a second Enter would start the game.
        if (!wasOpen || !hasOthers) PlayButton.Focus();
        if (item.CoverPath is { } path) _ = ShowPickCover(item.Game, path);
    }

    internal async Task ShowPickCover(Game game, string path)
    {
        // The ones of the list are half as wide.
        var width = Math.Max(1, _coverPixels) * 2;
        var (cover, backdrop) = await Task.Run(() => (CoverImage.Load(path, width), CoverImage.Load(path, BackdropPixels)));
        if (_pick != game) return;
        PickCover.ImageSource = cover;
        BackdropCover.ImageSource = backdrop;
        Backdrop.Visibility = backdrop is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ClearPickCover()
    {
        PickCover.ImageSource = null;
        BackdropCover.ImageSource = null;
        Backdrop.Visibility = Visibility.Collapsed;
    }

    /// <summary>Twice as wide as in the list, or what fits.</summary>
    private void OnBodySize(object sender, SizeChangedEventArgs e)
    {
        var width = Math.Min(_tileWidth * 2, Math.Min(e.NewSize.Width - TileMargin, (e.NewSize.Height - PickTextHeight) / CoverRatio));
        (PickFace.Width, PickFace.Height) = (Math.Max(0, width), Math.Max(0, width * CoverRatio));
    }

    private void OnPickKey(object sender, KeyEventArgs e) => e.Handled = IsHeldEnter(e.Key, e.IsRepeat);

    /// <summary>Held down, it would go from "another" to "play" when there are no others.</summary>
    internal static bool IsHeldEnter(Key key, bool isRepeat) => key == Key.Enter && isRepeat;

    public void CloseMenus()
    {
        if (_openMenu is not { } menu) return;
        _openMenu = null;
        menu.IsOpen = false;
    }

    public void ShowWeek(PlayWeek week, DateTime today, bool hasEarlier, bool hasLater)
    {
        if (!IsWeekOpen)
        {
            ClosePick();
            CloseTagName();
            ClosePin();
            Scroller.Visibility = Visibility.Hidden;
            WeekPanel.Visibility = WeekScroller.Visibility = Visibility.Visible;
            Fit();
        }

        WeekPanel.Show(week, today, hasEarlier, hasLater);
    }

    private bool IsWeekOpen => WeekPanel.Visibility == Visibility.Visible;

    private void CloseWeek()
    {
        if (!IsWeekOpen) return;
        WeekPanel.Clear();
        WeekPanel.Visibility = WeekScroller.Visibility = Visibility.Collapsed;
        Scroller.Visibility = Visibility.Visible;
        Fit();
        SearchBox.Focus();
    }

    /// <summary>Closes what covers the list: the random game or the week.</summary>
    public void ClosePick()
    {
        CloseWeek();
        if (_pick is null) return;
        _pick = null;
        PickName.Text = PickTags.Text = "";
        ClearPickCover();
        PickPanel.Visibility = Visibility.Collapsed;
        Scroller.Visibility = Visibility.Visible;
        Fit();
        SearchBox.Focus();
    }

    public void AskPin(PinPrompt prompt)
    {
        // Closing it later would take the focus away in the middle of the PIN.
        ClosePick();
        CloseTagName();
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
        CloseMenus();
        ClosePick();
        CloseTagName();
        ClosePin();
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
        Forget();
        Dismissed?.Invoke();
    }

    internal void Forget()
    {
        // Everything is forgotten on close: the text, the open lock and the covers in memory.
        _loading.Cancel();
        _covers.Clear();
        Tiles.ItemsSource = null;
        ShowTagFilters([]);
        ShowBusy(false);
        ShowNsfwState(false);
        (_tagMenu, _menuGame) = (null, null);
        SearchBox.Clear();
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
        if (!CloseLast()) Dismiss();
        e.Handled = true;
    }

    /// <summary>What is open over the list, one each time.</summary>
    /// <returns>False when there is only the list.</returns>
    internal bool CloseLast()
    {
        if (PinPanel.Visibility == Visibility.Visible) ShowNsfwState(false);
        else if (_tagged is not null) CloseTagName();
        else if (_pick is not null || IsWeekOpen) ClosePick();
        else return false;
        return true;
    }

    /// <summary>As tall as the games need, up to the bottom of the screen.</summary>
    private double HeightFor(int total)
    {
        var filters = FiltersRow.Visibility == Visibility.Visible ? FiltersHeight : 0;
        var rows = Math.Max(1, (total + _columns - 1) / _columns);
        return Math.Min(rows * (_tileHeight + TileMargin) + PanelEdge + HeaderHeight + filters, (_screenBottom - _bar.Bottom) / _scale);
    }

    /// <summary>The random game and the week need more than one row of games.</summary>
    private void Fit()
    {
        if (!IsVisible) return;
        var height = HeightFor(_total);
        if (_pick is not null || IsWeekOpen)
        {
            var filters = FiltersRow.Visibility == Visibility.Visible ? FiltersHeight : 0;
            var body = IsWeekOpen ? WeekView.NeededHeight : _tileHeight * 2 + PickTextHeight;
            var needed = body + PanelEdge + HeaderHeight + filters;
            height = Math.Max(height, Math.Min(needed, (_screenBottom - _bar.Bottom) / _scale));
        }

        Resize(height);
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

    private void OnWeek(object sender, RoutedEventArgs e)
    {
        if (IsWeekOpen) CloseWeek();
        else WeekRequested?.Invoke(0);
    }

    private void OnMoveWeek(int weeks) => WeekRequested?.Invoke(weeks);

    private void OnRandom(object sender, RoutedEventArgs e) => RandomRequested?.Invoke();

    private void OnFavoritesFilter(object sender, RoutedEventArgs e)
    {
        ClosePick();
        Scroller.ScrollToTop();
        FavoritesFilterRequested?.Invoke();
    }

    private void OnAllFilter(object sender, RoutedEventArgs e)
    {
        ClosePick();
        Scroller.ScrollToTop();
        AllRequested?.Invoke();
    }

    private void OnMoreFilters(object sender, RoutedEventArgs e)
    {
        // The click changed it, and it only tells whether one of the ones inside is active.
        OnFiltersArranged();
        // A new one each time: one that belongs to the button would open with the right click too, with the tags of before.
        var menu = NewMoreMenu();
        (_openMenu, menu.PlacementTarget, menu.Placement, menu.IsOpen) = (menu, MoreFilter, PlacementMode.Bottom, true);
    }

    internal ContextMenu NewMoreMenu()
    {
        var menu = new ContextMenu { Style = (Style)Resources[typeof(ContextMenu)] };
        foreach (var tag in TagsThatDoNotFit())
        {
            var item = new MenuItem { Header = tag.Title, IsCheckable = true, IsChecked = tag.IsOn };
            item.Click += (_, _) => FilterBy(tag);
            menu.Items.Add(item);
        }

        return menu;
    }

    private void OnTagsMenu(object sender, RoutedEventArgs e)
    {
        _tagMenu = (MenuItem)sender;
        if (_menuGame is { } game) TagsRequested?.Invoke(game);
    }

    private void OnNewTag(object sender, RoutedEventArgs e) => OfMenu(AskTagName);

    /// <summary>The game is kept apart because a drawing of the list takes it away from its menu.</summary>
    private void OnTileMenuOpened(object sender, RoutedEventArgs e)
    {
        (_openMenu, _menuGame) = ((ContextMenu)sender, GameOf(sender));
        MenuOpened?.Invoke();
    }

    private void OfMenu(Action<Game>? act)
    {
        if (_menuGame is { } game) act?.Invoke(game);
    }

    private void OnTileMenuClosed(object sender, RoutedEventArgs e)
    {
        (_tagMenu, _openMenu) = (null, null);
        MenuClosed?.Invoke();
    }

    private void OnTagKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _tagged is not { } game) return;
        e.Handled = true;
        if (!e.IsRepeat) TagCreated?.Invoke(game, TagBox.Text);
    }

    private void OnOrderMenu(object sender, RoutedEventArgs e)
    {
        var menu = OrderButton.ContextMenu!;
        (menu.PlacementTarget, menu.Placement, menu.IsOpen) = (OrderButton, PlacementMode.Bottom, true);
    }

    private void OnOrderByLastPlayed(object sender, RoutedEventArgs e) => Sort(GameOrder.LastPlayed);

    private void OnOrderByName(object sender, RoutedEventArgs e) => Sort(GameOrder.Name);

    private void OnOrderByPlayTime(object sender, RoutedEventArgs e) => Sort(GameOrder.PlayTime);

    private void Sort(GameOrder order)
    {
        ClosePick();
        Scroller.ScrollToTop();
        OrderRequested?.Invoke(order);
    }

    private void OnFavorite(object sender, RoutedEventArgs e) => OfMenu(FavoriteRequested);

    private void OnHide(object sender, RoutedEventArgs e) => OfMenu(HideRequested);

    private void OnMark(object sender, RoutedEventArgs e) => OfMenu(MarkRequested);

    private void OnEdit(object sender, RoutedEventArgs e) => OfMenu(EditRequested);
}
