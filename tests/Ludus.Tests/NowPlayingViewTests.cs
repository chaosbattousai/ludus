using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ludus.App.Views;

namespace Ludus.Tests;

[Collection(LanguageChange.Name)]
public class NowPlayingViewTests
{
    private static readonly Ludus.Domain.Game Game = Make.ManualGame(1, "Sample game");

    [Fact]
    public void All_four_meters_leave_room_for_the_compact_arrow_on_a_narrow_monitor() => OnScreenThread.Run(() =>
    {
        var window = new BarWindow();
        window.ShowMeters([("CPU", "48° | 100%"), ("GPU", "48° | 100%"), ("RAM", "100%"), ("FPS", "120")]);
        window.ShowNowPlaying(Game, null, true);
        Lay(window, 450);
        Assert.True(window.CompactGameTitle.ActualWidth >= 40);
        Assert.True(window.ExpandNowPlaying.ActualWidth >= 24);
        var end = window.ExpandNowPlaying.TranslatePoint(new Point(window.ExpandNowPlaying.ActualWidth, 0), window.MetersPanel);
        Assert.True(end.X <= 0);
    });

    [Fact]
    public void Expanded_compact_and_idle_have_their_own_height() => OnScreenThread.Run(() =>
    {
        var window = new BarWindow();
        Assert.Equal(48, window.Height);

        window.ShowNowPlaying(Game, null, false);
        Assert.Equal(180, window.Height);
        Assert.Equal(Visibility.Visible, window.NowPlayingStrip.Visibility);
        Assert.Equal(Visibility.Collapsed, window.NowPlayingCompact.Visibility);
        Assert.Equal(Visibility.Collapsed, window.NowPlayingBanner.Visibility);

        window.ShowNowPlaying(Game, null, true);
        Assert.Equal(48, window.Height);
        Assert.Equal(Visibility.Collapsed, window.NowPlayingStrip.Visibility);
        Assert.Equal(Visibility.Visible, window.NowPlayingCompact.Visibility);

        window.ShowNowPlaying(null, null, false);
        Assert.Equal((48, Visibility.Collapsed, ""), (window.Height, window.NowPlayingCompact.Visibility, window.CompactGameTitle.Text));
    });

    [Fact]
    public void The_summary_says_that_it_ended_with_the_time_of_the_week_until_the_next_game() => OnScreenThread.Run(() =>
    {
        var window = new BarWindow();
        window.ShowNowPlaying(Game, null, false);
        window.ShowElapsed(TimeSpan.FromSeconds(5078));
        window.ShowSummary(22800);
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (window.PlayingHeading.Visibility, window.EndedHeading.Visibility));
        Assert.Equal(("01:24:38", "6 h 20 min esta semana"), (window.ExpandedElapsed.Text, window.NowPlayingTotal.Text));

        window.ShowNowPlaying(Game, null, true);
        window.ShowSummary(22800);
        Lay(window, 1080);
        Assert.Equal("01:24:38 · 6 h 20 min esta semana", window.CompactElapsed.Text);
        Assert.Equal(Visibility.Collapsed, window.CompactDot.Visibility);
        Lay(window, 550);
        Assert.Equal("01:24:38", window.CompactElapsed.Text);

        window.ShowNowPlaying(Game, null, true);
        Lay(window, 1080);
        Assert.Equal(("01:24:38", Visibility.Visible, Visibility.Visible), (window.CompactElapsed.Text, window.CompactDot.Visibility, window.PlayingHeading.Visibility));
    });

    [Fact]
    public void A_new_version_puts_a_dot_and_a_line_in_the_menu() => OnScreenThread.Run(() =>
    {
        var window = new BarWindow();
        Assert.Equal((Visibility.Collapsed, Visibility.Collapsed), (window.UpdateDot.Visibility, window.UpdateItem.Visibility));
        window.ShowUpdate("0.2.0");
        Assert.Equal((Visibility.Visible, Visibility.Visible, "Versión nueva: 0.2.0"), (window.UpdateDot.Visibility, window.UpdateItem.Visibility, (string)window.UpdateItem.Header));
        window.ShowUpdate(null);
        Assert.Equal((Visibility.Collapsed, Visibility.Collapsed), (window.UpdateDot.Visibility, window.UpdateItem.Visibility));
    });

    [Fact]
    public void Both_modes_share_elapsed_time_beyond_one_day() => OnScreenThread.Run(() =>
    {
        var window = new BarWindow();
        window.ShowNowPlaying(Game, null, false);
        window.ShowElapsed(TimeSpan.FromHours(25) + TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(3));
        Assert.Equal("25:02:03", window.ExpandedElapsed.Text);

        window.ShowNowPlaying(Game, null, true);
        Assert.Equal("25:02:03", window.CompactElapsed.Text);
    });

    [Fact]
    public void The_compact_title_keeps_its_accessible_name_when_the_elapsed_time_no_longer_fits() => OnScreenThread.Run(() =>
    {
        var window = new BarWindow();
        var game = Game with { Name = new string('W', 180) };
        window.ShowMeters([("CPU", "48° | 12%"), ("GPU", "48° | 3%"), ("RAM", "59%")]);
        window.ShowNowPlaying(game, null, true);
        window.ShowElapsed(TimeSpan.FromSeconds(5078));
        Lay(window, 1080);
        Assert.Equal(Visibility.Visible, window.CompactElapsed.Visibility);
        Lay(window, 550);
        Assert.Equal(Visibility.Collapsed, window.CompactElapsed.Visibility);
        Assert.Equal(TextTrimming.CharacterEllipsis, window.CompactGameTitle.TextTrimming);
        Assert.Equal(game.Name, AutomationProperties.GetName(window.CompactGameTitle));
        Assert.True(window.CompactGameTitle.ActualWidth > 0);
        Assert.True(window.NowPlayingCompact.TranslatePoint(default, window.MetersPanel).X + window.NowPlayingCompact.ActualWidth <= 0);
    });

    [Fact]
    public void Either_arrow_requests_a_mode_change() => OnScreenThread.Run(() =>
    {
        var window = new BarWindow();
        var requests = 0;
        window.ModeToggleRequested += () => requests++;
        window.ShowNowPlaying(Game, null, false);
        window.CollapseNowPlaying.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.ShowNowPlaying(Game, null, true);
        window.ExpandNowPlaying.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(2, requests);
    });

    [Theory]
    [InlineData("es", "Expandir", "Contraer", "42 h en total")]
    [InlineData("en", "Expand", "Collapse", "42 h total")]
    public void The_arrows_and_total_are_localized(string language, string expand, string collapse, string total) => OnScreenThread.Run(() =>
    {
        try
        {
            TestLanguage.Speak(language);
            var window = new BarWindow();
            window.ShowNowPlaying(Game with { PlaySeconds = 42 * 3600 }, null, false);
            Assert.Equal(expand, AutomationProperties.GetName(window.ExpandNowPlaying));
            Assert.Equal(collapse, AutomationProperties.GetName(window.CollapseNowPlaying));
            Assert.Equal(total, window.NowPlayingTotal.Text);
            window.ShowNowPlaying(Game, null, false);
            Assert.Equal(Visibility.Collapsed, window.NowPlayingTotal.Visibility);
        }
        finally
        {
            TestLanguage.Use();
        }
    });

    [Fact]
    public void Ticking_and_repeated_observation_keep_the_cover_and_height() => OnScreenThread.Run(() =>
    {
        using var temp = new TempFolder();
        var path = temp.Path("cover.png");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(48, 24, 96, 96, PixelFormats.Bgr32, null, new byte[48 * 24 * 4], 48 * 4)));
        using (var file = File.Create(path)) encoder.Save(file);

        var window = new BarWindow();
        window.ShowNowPlaying(Game, path, false);
        WaitFor(() => window.NowPlayingCoverBrush.ImageSource is not null);
        var cover = window.NowPlayingCoverBrush.ImageSource;
        var backdrop = window.NowPlayingBackdropBrush.ImageSource;
        Assert.NotNull(backdrop);

        window.ShowElapsed(TimeSpan.FromSeconds(1));
        window.ShowNowPlaying(Game with { PlaySeconds = 60 }, path, false);
        window.ShowElapsed(TimeSpan.FromSeconds(2));
        Assert.Equal(180, window.Height);
        Assert.Same(cover, window.NowPlayingCoverBrush.ImageSource);
        Assert.Same(backdrop, window.NowPlayingBackdropBrush.ImageSource);

        window.ShowNowPlaying(Game with { IsCoverCustom = true }, path, false);
        var replacement = new PngBitmapEncoder();
        replacement.Frames.Add(BitmapFrame.Create(BitmapSource.Create(32, 16, 96, 96, PixelFormats.Bgr32, null, new byte[32 * 16 * 4], 32 * 4)));
        using (var file = File.Create(path)) replacement.Save(file);
        window.RefreshCustomCover();
        WaitFor(() => window.NowPlayingCoverBrush.ImageSource is not null &&
            !ReferenceEquals(cover, window.NowPlayingCoverBrush.ImageSource));

        Assert.Equal(32, ((BitmapSource)window.NowPlayingCoverBrush.ImageSource).PixelWidth);
        Lay(window, 400);
        Assert.Equal(Visibility.Collapsed, window.NowPlayingBanner.Visibility);
        Assert.Equal(Visibility.Visible, window.NowPlayingBackdrop.Visibility);
        Lay(window, 1080);
        Assert.Equal(Visibility.Visible, window.NowPlayingBanner.Visibility);

        window.ShowNowPlaying(null, null, false);
        Assert.Null(window.NowPlayingCoverBrush.ImageSource);
        Assert.Null(window.NowPlayingBackdropBrush.ImageSource);
    });

    private static void WaitFor(Func<bool> condition)
    {
        var frame = new DispatcherFrame();
        var timeout = DateTime.UtcNow.AddSeconds(5);
        var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        poll.Tick += (_, _) => frame.Continue = !condition() && DateTime.UtcNow < timeout;
        poll.Start();
        Dispatcher.PushFrame(frame);
        poll.Stop();
        Assert.True(condition());
    }

    private static void Lay(BarWindow window, double width)
    {
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(width, window.Height));
        content.Arrange(new Rect(0, 0, width, window.Height));
        content.UpdateLayout();
    }
}
