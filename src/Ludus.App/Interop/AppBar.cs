using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Ludus.App.Interop;

/// <summary>Reserves a strip at the top of a monitor, the way the taskbar does, and gives it back on dispose.</summary>
internal sealed class AppBar : IDisposable
{
    private const uint New = 0, Remove = 1, QueryPosition = 2, SetPosition = 3, TopEdge = 1;
    private const int PositionChanged = 1, DisplayChange = 0x007E, DpiChanged = 0x02E0;

    private readonly HwndSource _source;
    private double _height;
    private readonly uint _callback = Native.RegisterWindowMessage("Ludus.AppBar");
    private readonly uint _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private Func<MonitorInfo?> _chooseMonitor = () => null;
    private MonitorInfo? _monitor;
    private readonly DispatcherTimer _watch;
    private bool _isPlacing, _isBehind;
    private DispatcherOperation? _dpiPlacement;

    /// <param name="height">In WPF units; scaled to the monitor.</param>
    public AppBar(HwndSource source, double height)
    {
        _source = source;
        _height = height;
        _source.AddHook(OnMessage);
        _watch = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => GiveWay(), source.Dispatcher);
    }

    public PixelRect Area { get; private set; }

    /// <param name="chooseMonitor">Asked again every time the monitors change.</param>
    public void Place(Func<MonitorInfo?> chooseMonitor)
    {
        _chooseMonitor = chooseMonitor;
        Place(always: true);
    }

    public void SetHeight(double height)
    {
        if (_height == height) return;
        _height = height;
        Place(always: false);
    }

    public void Dispose()
    {
        _watch.Stop();
        _dpiPlacement?.Abort();
        _source.RemoveHook(OnMessage);
        Release();
    }

    /// <param name="always">
    /// False to do nothing when the place is still right: reserving it again would notify the other bars, which
    /// may answer the same way without end.
    /// </param>
    private void Place(bool always)
    {
        // Reserving the space notifies every app bar, this one included.
        if (_isPlacing || _chooseMonitor() is not { } monitor) return;
        _isPlacing = true;
        try
        {
            var isNew = _monitor?.Id != monitor.Id;
            if (isNew)
            {
                Release();
                var register = Data();
                SHAppBarMessage(New, ref register);
            }

            _monitor = monitor;
            var height = (int)Math.Round(_height * monitor.Scale);
            var data = Data();
            data.Area = monitor.Bounds with { Bottom = monitor.Bounds.Top + height };
            SHAppBarMessage(QueryPosition, ref data);
            data.Area = data.Area with { Bottom = data.Area.Top + height };
            if (!always && !isNew && data.Area == Area) return;
            SHAppBarMessage(SetPosition, ref data);
            Area = data.Area;
            Native.Move(_source.Handle, Area);
        }
        finally
        {
            _isPlacing = false;
        }
    }

    /// <summary>Goes behind a full-screen app on this monitor, and back to the front when it ends.</summary>
    private void GiveWay()
    {
        if (_monitor is not { } monitor || FullScreen.IsCovered(monitor.Bounds) is var isCovered && isCovered == _isBehind) return;
        _isBehind = isCovered;
        Native.Order(_source.Handle, isCovered ? Native.Bottom : Native.TopMost);
    }

    private void Release()
    {
        if (_monitor is null) return;
        _monitor = null;
        var data = Data();
        SHAppBarMessage(Remove, ref data);
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == _taskbarCreated)
        {
            // Explorer forgets every reservation when it restarts.
            _monitor = null;
            Place(always: true);
        }
        else if (message == DisplayChange)
        {
            Place(always: true);
        }
        else if (message == DpiChanged && !_isPlacing)
        {
            // Let WPF finish applying the new scale before updating the shell reservation.
            _dpiPlacement ??= _source.Dispatcher.InvokeAsync(() =>
            {
                _dpiPlacement = null;
                Place(always: false);
            }, DispatcherPriority.Loaded);
        }
        else if (message == _callback && wParam == PositionChanged)
        {
            Place(always: false);
        }

        return IntPtr.Zero;
    }

    private AppBarData Data() => new()
    {
        Size = Marshal.SizeOf<AppBarData>(), Window = _source.Handle, Callback = _callback, Edge = TopEdge
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public int Size;
        public IntPtr Window;
        public uint Callback, Edge;
        public PixelRect Area;
        public IntPtr Param;
    }

    [DllImport("shell32.dll")] private static extern IntPtr SHAppBarMessage(uint message, ref AppBarData data);
}
