using Ludus.App.Controllers;

namespace Ludus.App.Interop;

public class StoreWindows : IStoreWindows
{
    public bool IsOpen(string program) => Of(program).Any();

    public void Close(string program)
    {
        foreach (var window in Of(program)) Native.RequestClose(window);
    }

    private static IEnumerable<IntPtr> Of(string program) =>
        Native.MainWindows()
            .Where(w => string.Equals(Path.GetFileName(Native.ProgramOf(w.Process)), program, StringComparison.OrdinalIgnoreCase))
            .Select(w => w.Window);
}
