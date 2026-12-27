using System.Runtime.InteropServices;

namespace Ludus.App.Interop;

/// <summary>Physical pixels.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

/// <param name="Id">Names the monitor itself, so it survives a change of port order, unlike \\.\DISPLAY2.</param>
public record MonitorInfo(string Id, string Name, bool IsPrimary, PixelRect Bounds, double Scale);

public static class MonitorChoice
{
    public static MonitorInfo? Choose(IReadOnlyList<MonitorInfo> monitors, string? savedId) =>
        monitors.FirstOrDefault(m => m.Id == savedId) ?? monitors.FirstOrDefault(m => !m.IsPrimary) ?? monitors.FirstOrDefault();
}

public static class Monitors
{
    private const uint Primary = 1, InterfaceName = 1;

    public static IReadOnlyList<MonitorInfo> List()
    {
        var found = new List<MonitorInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, _, _, _) =>
        {
            var info = new NativeMonitor { Size = Marshal.SizeOf<NativeMonitor>() };
            if (!GetMonitorInfo(handle, ref info)) return true;
            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            var hasDevice = EnumDisplayDevices(info.Device, 0, ref device, InterfaceName);
            _ = GetDpiForMonitor(handle, 0, out var dpi, out _);
            found.Add(new MonitorInfo(
                hasDevice && device.Id.Length > 0 ? device.Id : info.Device,
                hasDevice && device.Description.Length > 0 ? device.Description : info.Device,
                (info.Flags & Primary) != 0,
                info.Bounds,
                dpi == 0 ? 1 : dpi / 96.0));
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr param);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeMonitor
    {
        public int Size;
        public PixelRect Bounds, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint State;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref NativeMonitor info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice result, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
}
