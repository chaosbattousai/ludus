using System.Windows;
using System.Windows.Media;
using Ludus.Domain;

namespace Ludus.App.Views;

/// <summary>The colors in use. The bar and the drawer draw their own look; the normal windows take the one of Windows 11.</summary>
internal static class Palette
{
#pragma warning disable WPF0001 // The theme is complete, only its API is still marked as experimental.
    private static Theme? _current;
    private static Color _accent;
    private static ResourceDictionary? _colors;

    /// <summary>Everything on the screen changes at once.</summary>
    public static void Use(Theme theme)
    {
        // The palette reads the accent color of Windows only once, when it is loaded.
        if (theme == _current && SystemColors.AccentColor == _accent) return;
        var app = Application.Current;
        var before = _colors;
        _colors = new ResourceDictionary { Source = new Uri($"/Ludus;component/Views/Themes/{theme}.xaml", UriKind.Relative) };
        // The new ones first, so that no color is ever missing.
        app.Resources.MergedDictionaries.Add(_colors);
        app.Resources.MergedDictionaries.Remove(before);
        (_current, _accent) = (theme, SystemColors.AccentColor);
        foreach (Window window in app.Windows)
        {
            if (window.ThemeMode != ThemeMode.None) Dress(window);
        }
    }

    /// <summary>For the normal windows, before their content is made.</summary>
    public static void Dress(Window window) => window.ThemeMode = _current == Theme.Light ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001
}
