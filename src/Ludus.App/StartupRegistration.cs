using Microsoft.Win32;

namespace Ludus.App;

/// <summary>Starts the app at logon through the current user's Run key.</summary>
public class StartupRegistration(string executablePath, string keyPath = StartupRegistration.RunKey)
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const string ValueName = "Ludus";

    public void Apply(bool enabled)
    {
        if (enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath);
            key.SetValue(ValueName, $"\"{executablePath}\"");
        }
        else
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
