using System.Runtime.InteropServices;

namespace Ludus.App.Interop;

/// <summary>
/// For elapsed play time only. Anchor once to UTC, then use Windows working time,
/// which excludes sleep and hibernation and is independent of wall clock adjustments.
/// </summary>
internal sealed class AwakeClock(Func<long> readTicks) : TimeProvider
{
    private readonly DateTimeOffset _origin = DateTimeOffset.UtcNow.AddTicks(-readTicks());

    public AwakeClock() : this(ActiveTicks) { }

    public override DateTimeOffset GetUtcNow() => _origin.AddTicks(readTicks());

    private static long ActiveTicks()
    {
        // The native counter and TimeSpan both use 100 ns ticks.
        if (!QueryUnbiasedInterruptTime(out var ticks)) throw new System.ComponentModel.Win32Exception();
        return ticks;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool QueryUnbiasedInterruptTime(out long ticks);
}
