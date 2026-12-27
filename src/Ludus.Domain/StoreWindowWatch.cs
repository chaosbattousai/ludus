namespace Ludus.Domain;

public enum StoreWindowStep { Wait, Close, Stop }

/// <summary>Decides when to close the window that a store opens after one of its games ends.</summary>
public class StoreWindowWatch(DateTimeOffset launchedAt)
{
    private static readonly TimeSpan
        LongestStart = TimeSpan.FromMinutes(10),
        LongestLook = TimeSpan.FromSeconds(30),
        LongestClose = TimeSpan.FromSeconds(2);

    private DateTimeOffset? _startedAt;
    private DateTimeOffset? _endedAt;
    private bool _wasBehindGame;
    private DateTimeOffset? _closedAt;
    private int _closesLeft;

    public StoreWindowStep Next(bool isRunning, bool isWindowOpen, DateTimeOffset now)
    {
        if (isRunning)
        {
            _startedAt ??= now;
            _endedAt = null;
            _wasBehindGame = isWindowOpen;
            return StoreWindowStep.Wait;
        }

        if (_startedAt is null) return now - launchedAt >= LongestStart ? StoreWindowStep.Stop : StoreWindowStep.Wait;

        if (_endedAt is null)
        {
            _endedAt = now;
            _closedAt = null;
            // Closing the one that was behind the game does not avoid the one that the store opens when it ends.
            _closesLeft = _wasBehindGame ? 2 : 1;
        }

        if (now - _endedAt >= LongestLook) return StoreWindowStep.Stop;

        if (!isWindowOpen)
        {
            _closedAt = null;
            return StoreWindowStep.Wait;
        }

        // One still there after a while ignored the close, or the store showed it again before anyone could see it gone.
        if (_closedAt is { } closed ? now - closed < LongestClose : _closesLeft == 0) return StoreWindowStep.Wait;

        if (_closedAt is null) _closesLeft--;
        _closedAt = now;
        return StoreWindowStep.Close;
    }
}
