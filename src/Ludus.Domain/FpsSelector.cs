namespace Ludus.Domain;

/// <summary>
/// Chooses whose frame rate is shown. Many desktop apps draw frames too, so the game is a process inside a game
/// folder that has been in front, until it stops drawing.
/// </summary>
public class FpsSelector
{
    private const uint ActiveMilliseconds = 2000;

    private uint? _game;

    public int? Select(IReadOnlyList<RtssEntry> entries, uint frontProcess, IReadOnlyList<string> gameFolders, uint nowTicks)
    {
        // Unsigned differences stay right when the counter wraps.
        var active = entries.Where(e => unchecked(nowTicks - e.To) < ActiveMilliseconds && Rate(e) is not null).ToList();
        var chosen = active.FirstOrDefault(e => e.ProcessId == frontProcess && GameFolders.Contain(gameFolders, e.Path))
            ?? active.FirstOrDefault(e => e.ProcessId == _game);
        _game = chosen?.ProcessId;
        return chosen is null ? null : Rate(chosen);
    }

    private static int? Rate(RtssEntry entry)
    {
        var span = unchecked((int)(entry.To - entry.From));
        return span > 0 && entry.Frames > 0 ? (int)Math.Round(1000.0 * entry.Frames / span) : null;
    }
}
