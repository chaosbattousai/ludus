using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Ludus.App.Views;

/// <summary>Turns while something is being done.</summary>
public partial class BusyCircle : UserControl
{
    public BusyCircle() => InitializeComponent();

    public void Show(bool isBusy)
    {
        // An animation left behind keeps drawing even when nobody sees it.
        BeginAnimation(OpacityProperty, null);
        Turn.BeginAnimation(RotateTransform.AngleProperty, null);
        Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
        if (!isBusy) return;

        // Nearly everything ends before this, and then a flash of the circle would only distract.
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150))
        {
            BeginTime = TimeSpan.FromMilliseconds(300)
        });
        Turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1))
        {
            RepeatBehavior = RepeatBehavior.Forever
        });
    }
}
