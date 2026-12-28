using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Ludus.App.Interop;

namespace Ludus.Tests;

public sealed class StoreInteropTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void An_unreadable_process_table_is_not_an_empty_desktop()
    {
        static bool Fail(uint[] ids, uint size, out uint used)
        {
            used = 0;
            return false;
        }

        Assert.Throws<System.ComponentModel.Win32Exception>(() => Native.ReadProcesses(Fail));
    }

    [Fact]
    public void A_program_inside_the_folder_counts_until_it_ends()
    {
        var program = _temp.Path(@"game\bin\play.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(program)!);
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), program);
        var processes = new GameProcesses();
        Assert.False(processes.IsRunning(_temp.Path("game")));

        using var process = Process.Start(new ProcessStartInfo(program, "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            Assert.True(processes.IsRunning(_temp.Path("game")));
            Assert.True(processes.IsRunning(_temp.Path("game")));
            Assert.False(processes.IsRunning(_temp.Path("gam")));
            Assert.True(processes.IsRunning(_temp.Path("game")));
        }
        finally
        {
            process.Kill();
            process.WaitForExit();
        }

        // Windows takes a moment to stop listing it, and the handle that this test still holds must not keep it there.
        Assert.True(SpinWait.SpinUntil(() => !processes.IsRunning(_temp.Path("game")), TimeSpan.FromSeconds(3)));
    }

    /// <summary>The window is out of the screen, and like the one of the store it hides instead of closing.</summary>
    [Fact]
    public void Only_a_window_in_sight_is_open_and_it_gets_the_same_as_its_X()
    {
        var me = Path.GetFileName(Environment.ProcessPath!);
        var windows = new StoreWindows();
        using var shown = new ManualResetEventSlim();
        using var hidden = new ManualResetEventSlim();
        Dispatcher? dispatcher = null;
        var thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            var window = new Window
            {
                Title = "Store", Left = -30000, Top = -30000, Width = 50, Height = 50, ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            window.Closing += (_, e) =>
            {
                e.Cancel = true;
                window.Hide();
                hidden.Set();
            };
            window.Show();
            // None of these is the window of a store, and they stay when it hides.
            var tool = Aside("Tool", WindowStyle.ToolWindow);
            tool.Show();
            var owned = Aside("Owned", WindowStyle.SingleBorderWindow);
            owned.Owner = tool;
            owned.Show();
            Aside("", WindowStyle.SingleBorderWindow).Show();
            shown.Set();
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try
        {
            Assert.True(shown.Wait(10000));
            Assert.True(windows.IsOpen(me));
            Assert.False(windows.IsOpen("other.exe"));
            windows.Close("other.exe");
            Assert.True(windows.IsOpen(me));
            windows.Close(me);
            Assert.True(hidden.Wait(10000));
            Assert.False(windows.IsOpen(me));
        }
        finally
        {
            dispatcher?.InvokeShutdown();
            thread.Join();
        }
    }

    [Fact]
    public void The_program_of_a_process_with_more_permissions_is_known_too()
    {
        using var services = Process.GetProcessesByName("services").Single();
        Assert.Equal(Path.Combine(Environment.SystemDirectory, "services.exe"), Native.ProgramOf((uint)services.Id), ignoreCase: true);
        Assert.Null(Native.ProgramOf(uint.MaxValue - 3));
    }

    private static Window Aside(string title, WindowStyle style) => new()
    {
        Title = title, WindowStyle = style, Left = -30000, Top = -30000, Width = 50, Height = 50, ShowActivated = false,
        WindowStartupLocation = WindowStartupLocation.Manual
    };
}
