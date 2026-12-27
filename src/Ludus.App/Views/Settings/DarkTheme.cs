using System.Windows;

namespace Ludus.App.Views.Settings;

/// <summary>The Windows 11 look for the normal windows; the bar and the drawer draw their own.</summary>
internal static class DarkTheme
{
#pragma warning disable WPF0001 // The theme is complete, only its API is still marked as experimental.
    public static void Apply(Window window) => window.ThemeMode = ThemeMode.Dark;
#pragma warning restore WPF0001
}
