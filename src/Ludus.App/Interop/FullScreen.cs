using System.Runtime.InteropServices;
using System.Text;

namespace Ludus.App.Interop;

/// <summary>
/// Tells whether an app fills a monitor. Windows has a notice for this, but it is not reliable on a second monitor
/// and ends as soon as the user clicks on the other one.
/// </summary>
internal static class FullScreen
{
    private const int ExtendedStyle = -20, ClickThrough = 0x20, Cloaked = 14;

    public static bool IsCovered(PixelRect monitor) => IsCovered(WindowsFrontToBack(), monitor);

    /// <summary>The window in the middle of the monitor decides, so small ones in front do not matter.</summary>
    internal static bool IsCovered(IEnumerable<PixelRect> frontToBack, PixelRect monitor)
    {
        var (x, y) = (monitor.Left + monitor.Width / 2, monitor.Top + monitor.Height / 2);
        foreach (var window in frontToBack)
        {
            if (window.Left > x || window.Right <= x || window.Top > y || window.Bottom <= y) continue;
            return window.Left <= monitor.Left && window.Top <= monitor.Top
                && window.Right >= monitor.Right && window.Bottom >= monitor.Bottom;
        }

        return false;
    }

    private static IEnumerable<PixelRect> WindowsFrontToBack()
    {
        // Bounded, because the order may change while it is followed.
        var window = GetTopWindow(IntPtr.Zero);
        for (var i = 0; i < 2000 && window != IntPtr.Zero; i++, window = GetWindow(window, 2))
        {
            if (IsWindowVisible(window) && !IsIconic(window) && IsApp(window) && GetWindowRect(window, out var area)) yield return area;
        }
    }

    /// <summary>Leaves out this app, the desktop, windows of other virtual desktops and overlays that let clicks through.</summary>
    private static bool IsApp(IntPtr window)
    {
        _ = GetWindowThreadProcessId(window, out var process);
        if (process == Environment.ProcessId || (GetWindowLongPtr(window, ExtendedStyle) & ClickThrough) != 0) return false;
        if (DwmGetWindowAttribute(window, Cloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0) return false;
        var name = new StringBuilder(32);
        _ = GetClassName(window, name, name.Capacity);
        return name.ToString() is not ("Progman" or "WorkerW");
    }

    [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr parent);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out PixelRect area);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
}
