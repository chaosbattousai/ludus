using Ludus.App.Controllers;

namespace Ludus.App.Interop;

public class RunningPrograms : IRunningPrograms
{
    public IReadOnlyList<string> List() => [.. Native.Processes().Where(p => p != 0).Select(Native.ProgramOf).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
}
