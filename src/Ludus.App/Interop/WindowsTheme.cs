using Microsoft.Win32;

namespace Ludus.App.Interop;

/// <summary>The mode that Windows asks of the programs.</summary>
public static class WindowsTheme
{
    public const string DefaultKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Light when it does not say, as in a Windows where nobody chose.</summary>
    public static bool IsLight(string key = DefaultKey)
    {
        using var values = Registry.CurrentUser.OpenSubKey(key);
        return values?.GetValue("AppsUseLightTheme") is not 0;
    }
}
