using System.Windows;
using System.Windows.Controls;

namespace Ludus.App.Views;

/// <summary>One row with the children that fit. The last child leads to the rest, and is only there when some do not fit.</summary>
public class FilterRow : Panel
{
    /// <summary>Out of the row, which clips it. Hiding it would change the layout again.</summary>
    private const double Away = -10000;

    public FilterRow() => ClipToBounds = true;

    /// <summary>How many fit, without the last child.</summary>
    public int Fitting { get; private set; }

    /// <summary>After the row was laid out.</summary>
    public event Action? Arranged;

    protected override Size MeasureOverride(Size available)
    {
        foreach (UIElement child in InternalChildren) child.Measure(new Size(double.PositiveInfinity, available.Height));
        var wanted = InternalChildren.Cast<UIElement>().SkipLast(1).Sum(c => c.DesiredSize.Width);
        var height = InternalChildren.Cast<UIElement>().Select(c => c.DesiredSize.Height).DefaultIfEmpty().Max();
        return new Size(Math.Min(wanted, available.Width), height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        if (InternalChildren.Count == 0) return size;
        var rest = InternalChildren[^1];
        var widths = InternalChildren.Cast<UIElement>().SkipLast(1).Select(c => c.DesiredSize.Width).ToList();
        Fitting = CountFitting(widths, rest.DesiredSize.Width, size.Width);

        var x = 0.0;
        for (var i = 0; i < widths.Count; i++)
        {
            InternalChildren[i].Arrange(new Rect(i < Fitting ? x : Away, 0, widths[i], size.Height));
            if (i < Fitting) x += widths[i];
        }

        rest.Arrange(new Rect(Fitting < widths.Count ? x : Away, 0, rest.DesiredSize.Width, size.Height));
        Arranged?.Invoke();
        return size;
    }

    /// <param name="rest">The width of the one that leads to the others.</param>
    internal static int CountFitting(IReadOnlyList<double> widths, double rest, double available)
    {
        // Half a pixel, because the sums do not come out exact.
        if (widths.Sum() <= available + 0.5) return widths.Count;
        var count = 0;
        for (var used = rest; count < widths.Count && used + widths[count] <= available + 0.5; count++) used += widths[count];
        return count;
    }
}
