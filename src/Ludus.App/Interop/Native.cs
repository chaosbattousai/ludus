using System.Runtime.InteropServices;

namespace Ludus.App.Interop;

/// <summary>Window calls that WPF does not cover. All coordinates are physical pixels.</summary>
internal static class Native
{
    public static readonly IntPtr Bottom = 1, TopMost = -1;

    private const uint NoMove = 0x2, NoSize = 0x1, KeepOrder = 0x4, KeepFocus = 0x10;
    private const int ExtendedStyle = -20, ToolWindow = 0x80, NoActivate = 0x08000000;
    private const int ProcessNameClass = 88;
    private const uint Owner = 4, CloseMessage = 0x10;

    public static void Move(IntPtr window, PixelRect area) =>
        SetWindowPos(window, IntPtr.Zero, area.Left, area.Top, area.Width, area.Height, KeepOrder | KeepFocus);

    public static void Order(IntPtr window, IntPtr after) =>
        SetWindowPos(window, after, 0, 0, 0, 0, NoMove | NoSize | KeepFocus);

    public static void BringToFront(IntPtr window) => _ = SetForegroundWindow(window);

    /// <summary>Takes the window out of Alt+Tab and, optionally, never gives it the focus.</summary>
    public static void MakeToolWindow(IntPtr window, bool neverActivate) =>
        SetWindowLongPtr(window, ExtendedStyle,
            GetWindowLongPtr(window, ExtendedStyle) | ToolWindow | (neverActivate ? NoActivate : 0));

    /// <summary>A cloaked window works and draws as always, but is not on the screen.</summary>
    public static void Cloak(IntPtr window, bool isCloaked)
    {
        var value = isCloaked ? 1 : 0;
        _ = DwmSetWindowAttribute(window, 13, ref value, sizeof(int));
    }

    public static uint FrontProcess()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var process);
        return process;
    }

    /// <summary>
    /// The path of a running program, or null when it ended. Asking the system instead of the process also gives the
    /// ones with more permissions than this app, as a game with anti-cheat may be.
    /// </summary>
    public static string? ProgramOf(uint process)
    {
        const int bytes = 2048;
        var buffer = Marshal.AllocHGlobal(bytes);
        try
        {
            var name = new ProcessName { Process = (IntPtr)process, MaximumLength = bytes, Buffer = buffer };
            return NtQuerySystemInformation(ProcessNameClass, ref name, Marshal.SizeOf<ProcessName>(), IntPtr.Zero) == 0 && name.Length > 0
                ? WithDrive(Marshal.PtrToStringUni(buffer, name.Length / sizeof(char)))
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>The system names the disk, as in \Device\HarddiskVolume3\Windows, and not its letter.</summary>
    private static string WithDrive(string path)
    {
        foreach (var (device, drive) in _drives)
        {
            if (path.StartsWith(device, StringComparison.OrdinalIgnoreCase)) return drive + path[device.Length..];
        }

        return path;
    }

    private static IReadOnlyList<(string Device, string Drive)> Drives()
    {
        List<(string, string)> drives = [];
        var device = new char[512];
        foreach (var drive in Environment.GetLogicalDrives())
        {
            if (QueryDosDevice(drive.TrimEnd('\\'), device, device.Length) == 0) continue;
            drives.Add((new string(device, 0, Array.IndexOf(device, '\0')) + '\\', drive));
        }

        return drives;
    }

    public static IReadOnlyList<uint> Processes()
    {
        // A disk may have been connected since the last time.
        _drives = Drives();
        return ReadProcesses(EnumProcesses);
    }

    internal delegate bool ProcessReader(uint[] ids, uint size, out uint used);

    internal static IReadOnlyList<uint> ReadProcesses(ProcessReader read)
    {
        var ids = new uint[1024];
        while (true)
        {
            var capacity = (uint)ids.Length * sizeof(uint);
            if (!read(ids, capacity, out var bytes)) throw new System.ComponentModel.Win32Exception();
            if (bytes < capacity) return ids[..(int)(bytes / sizeof(uint))];
            // A full list may be a cut one.
            ids = new uint[ids.Length * 2];
        }
    }

    /// <summary>The windows that the user can see or has minimized, without menus, messages and other helpers.</summary>
    public static IReadOnlyList<(IntPtr Window, uint Process)> MainWindows()
    {
        List<(IntPtr, uint)> found = [];
        EnumWindows((window, parameter) =>
        {
            var isMain = IsWindowVisible(window) && GetWindow(window, Owner) == IntPtr.Zero && GetWindowTextLength(window) > 0 &&
                (GetWindowLongPtr(window, ExtendedStyle) & ToolWindow) == 0;
            if (isMain)
            {
                _ = GetWindowThreadProcessId(window, out var process);
                found.Add((window, process));
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>The same as its X. It does not wait for the program.</summary>
    public static void RequestClose(IntPtr window) => _ = PostMessage(window, CloseMessage, IntPtr.Zero, IntPtr.Zero);

    private static volatile IReadOnlyList<(string Device, string Drive)> _drives = Drives();

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessName
    {
        public IntPtr Process;
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }

    private delegate bool WindowFound(IntPtr window, IntPtr parameter);

    [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int kind, ref ProcessName name, int size, IntPtr used);
    [DllImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", CharSet = CharSet.Unicode)] private static extern uint QueryDosDevice(string drive, [Out] char[] device, int length);
    [DllImport("kernel32.dll", EntryPoint = "K32EnumProcesses", SetLastError = true)] private static extern bool EnumProcesses([Out] uint[] ids, uint size, out uint used);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowFound found, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW")] private static extern int GetWindowTextLength(IntPtr window);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr first, IntPtr second);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
}
