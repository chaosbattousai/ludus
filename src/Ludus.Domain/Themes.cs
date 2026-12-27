namespace Ludus.Domain;

public enum Theme { Light, Dark }

public static class Themes
{
    /// <param name="saved">The one that the user chose, or null to follow Windows.</param>
    public static Theme Choose(Theme? saved, bool windowsIsLight) =>
        saved ?? (windowsIsLight ? Theme.Light : Theme.Dark);
}
