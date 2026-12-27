using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>Frame rate of the game being played, if any.</summary>
public class FpsMeter(
    Func<IReadOnlyList<RtssEntry>> readEntries, Func<uint> frontProcess, Func<IReadOnlyList<string>> gameFolders, Func<uint> ticks)
{
    private readonly FpsSelector _selector = new();
    private IReadOnlyList<string> _folders = [];
    private uint? _lastFront;

    public int? Read()
    {
        var entries = readEntries();
        if (entries.Count == 0) return null;

        // A new game always comes to the front, so this is when a folder just added starts to matter.
        var front = frontProcess();
        if (front != _lastFront)
        {
            _folders = gameFolders();
            _lastFront = front;
        }

        return _selector.Select(entries, front, _folders, ticks());
    }
}
