using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Ludus.Data.Sensors;

/// <summary>
/// CPU temperature as HWiNFO publishes it with Gadget reporting on. Windows only gives it to administrators, so it
/// is borrowed from a program that already has the rights.
/// </summary>
public class HwinfoCpuSensor(string keyPath, TimeProvider clock)
{
    public const string DefaultKey = @"Software\HWiNFO64\VSB";
    private const string Label = "CPU (Tctl/Tdie)";

    // HWiNFO rewrites the key every 2 seconds, and its values stay behind when it closes.
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(10);

    public int? Read()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            return key is null || IsStale(key) ? null : Temperature(key);
        }
        catch (IOException)
        {
            // The key was deleted while being read.
            return null;
        }
    }

    private bool IsStale(RegistryKey key) =>
        RegQueryInfoKey(key.Handle, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, out var written) != 0
        || clock.GetUtcNow().UtcDateTime - DateTime.FromFileTimeUtc(written) > MaxAge;

    private static int? Temperature(RegistryKey key)
    {
        foreach (var name in key.GetValueNames())
        {
            if (!name.StartsWith("Label", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(key.GetValue(name) as string, Label, StringComparison.OrdinalIgnoreCase)) continue;
            var raw = key.GetValue("ValueRaw" + name["Label".Length..]) as string;
            return double.TryParse(raw?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && double.IsFinite(value) ? (int)Math.Round(value) : null;
        }

        return null;
    }

    [DllImport("advapi32.dll", EntryPoint = "RegQueryInfoKeyW")]
    private static extern int RegQueryInfoKey(SafeRegistryHandle key, nint className, nint classLength, nint reserved,
        nint subKeys, nint maxSubKeyLength, nint maxClassLength, nint values, nint maxValueNameLength,
        nint maxValueLength, nint securityDescriptor, out long lastWriteTime);
}
