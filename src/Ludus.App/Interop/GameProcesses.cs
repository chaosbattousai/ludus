using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.App.Interop;

public class GameProcesses : IGameProcesses
{
    // The last one found, so that a long game does not make every program be looked at each time.
    private uint _known;

    public bool IsRunning(string folder)
    {
        // One that ended keeps its name while another program, such as the store, still holds it.
        var running = Native.Processes();
        if (running.Contains(_known) && IsInside(folder, _known)) return true;
        _known = running.FirstOrDefault(p => IsInside(folder, p));
        return _known != 0;
    }

    private static bool IsInside(string folder, uint process) =>
        process != 0 && Native.ProgramOf(process) is { } program && GameFolder.IsProgramOf(folder, program);
}
