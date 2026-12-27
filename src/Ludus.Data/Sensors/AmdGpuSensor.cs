using System.Runtime.InteropServices;

namespace Ludus.Data.Sensors;

/// <summary>GPU usage and temperature, asked from the AMD driver because it answers without administrator rights.</summary>
public sealed class AmdGpuSensor : IDisposable
{
    private const int EdgeTemperature = 8, GraphicsActivity = 19, SensorCount = 256, Ok = 0;

    // The driver keeps calling it, so it must never be collected.
    private static readonly Allocate Allocator = Marshal.AllocCoTaskMem;

    // The driver's structure is its own size followed by a (supported, value) pair per sensor. A plain int array
    // is pinned as it is, so reading does not allocate.
    private readonly int[] _log = new int[1 + SensorCount * 2];
    private IntPtr _context;
    private readonly int _adapter = -1;

    public AmdGpuSensor()
    {
        try
        {
            if (ADL2_Main_Control_Create(Allocator, 1, out _context) != Ok)
            {
                _context = IntPtr.Zero;
                return;
            }

            var count = 0;
            if (ADL2_Adapter_NumberOfAdapters_Get(_context, ref count) != Ok) return;
            // Some adapter entries are outputs or cards that report nothing.
            for (var i = 0; i < count && _adapter < 0; i++)
            {
                if (Query(i) && (Value(GraphicsActivity) ?? Value(EdgeTemperature)) is not null) _adapter = i;
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // No AMD driver, or one too old: the meter is simply not shown.
        }
    }

    public (int? Usage, int? Temperature) Read() =>
        _context != IntPtr.Zero && _adapter >= 0 && Query(_adapter) ? (Value(GraphicsActivity), Value(EdgeTemperature)) : default;

    public void Dispose()
    {
        if (_context == IntPtr.Zero) return;
        _ = ADL2_Main_Control_Destroy(_context);
        _context = IntPtr.Zero;
    }

    private bool Query(int adapter)
    {
        Array.Clear(_log);
        _log[0] = _log.Length * sizeof(int);
        return ADL2_New_QueryPMLogData_Get(_context, adapter, _log) == Ok;
    }

    private int? Value(int sensor) => _log[1 + sensor * 2] != 0 ? _log[2 + sensor * 2] : null;

    private delegate IntPtr Allocate(int size);

    [DllImport("atiadlxx.dll")] private static extern int ADL2_Main_Control_Create(Allocate allocate, int connectedOnly, out IntPtr context);
    [DllImport("atiadlxx.dll")] private static extern int ADL2_Main_Control_Destroy(IntPtr context);
    [DllImport("atiadlxx.dll")] private static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr context, ref int count);
    [DllImport("atiadlxx.dll")] private static extern int ADL2_New_QueryPMLogData_Get(IntPtr context, int adapter, [In, Out] int[] log);
}
