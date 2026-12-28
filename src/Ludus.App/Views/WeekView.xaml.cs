using System.Windows;
using System.Windows.Controls;
using Ludus.Domain;

namespace Ludus.App.Views;

/// <summary>What was played in a week, by day and by game.</summary>
public partial class WeekView : UserControl
{
    /// <summary>What it takes with all its games.</summary>
    public const double NeededHeight = 440;

    private const double TallestBar = 120;
    private const int MostGames = 5;

    public WeekView() => InitializeComponent();

    /// <summary>One week back, or forward.</summary>
    public event Action<int>? MoveRequested;
    public event Action? CloseRequested;

    public void Show(PlayWeek week, DateTime today, bool hasEarlier, bool hasLater)
    {
        RangeText.Text = $"{ShortDates.DayMonth(week.Start)} – {ShortDates.DayMonth(week.End.AddDays(-1))}";
        TotalText.Text = PlayTime.Exact(week.Seconds) is { Length: > 0 } total ? total : Texts.Get("week.empty");
        (PreviousButton.IsEnabled, NextButton.IsEnabled) = (hasEarlier, hasLater);

        var most = Math.Max(1, week.Days.Max());
        DayBars.ItemsSource = week.Days
            .Select((seconds, i) => (Day: week.Start.AddDays(i), Seconds: seconds))
            .Select(d => new Bar(ShortDates.Weekday(d.Day), PlayTime.Exact(d.Seconds), TallestBar * d.Seconds / most, d.Day == today.Date))
            .ToList();
        GameRows.ItemsSource = week.Games.Take(MostGames).Select(g => new Row(g.Game.Name, PlayTime.Exact(g.Seconds))).ToList();
    }

    public void Clear()
    {
        RangeText.Text = TotalText.Text = "";
        DayBars.ItemsSource = GameRows.ItemsSource = null;
    }

    private void OnPrevious(object sender, RoutedEventArgs e) => MoveRequested?.Invoke(-1);

    private void OnNext(object sender, RoutedEventArgs e) => MoveRequested?.Invoke(1);

    private void OnClose(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    public sealed record Bar(string Label, string Time, double Height, bool IsToday);

    public sealed record Row(string Name, string Time);
}
