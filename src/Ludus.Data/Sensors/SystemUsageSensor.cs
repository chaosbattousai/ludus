using System.Runtime.InteropServices;

namespace Ludus.Data.Sensors;

/// <summary>How busy the processor and the memory are, in percent, asked from Windows so nothing has to be installed.</summary>
public class SystemUsageSensor
{
    private long _idle, _total;

    /// <summary>Average since the previous call; null on the first one, which has nothing to compare with.</summary>
    public int? ReadCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
        // Kernel time already includes the idle time.
        long total = kernel + user, idleSpan = idle - _idle, totalSpan = total - _total;
        var isFirst = _total == 0;
        (_idle, _total) = (idle, total);
        return isFirst || totalSpan <= 0 ? null : (int)Math.Clamp(Math.Round(100.0 * (totalSpan - idleSpan) / totalSpan), 0, 100);
    }

    public int? ReadRam()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status) ? (int)status.Load : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, FreePhysical, TotalPage, FreePage, TotalVirtual, FreeVirtual, FreeExtended;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
