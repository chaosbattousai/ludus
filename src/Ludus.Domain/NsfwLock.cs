using System.Security.Cryptography;

namespace Ludus.Domain;

public enum PinResult { Ok, Wrong, Blocked, Mismatch, Invalid }

/// <summary>
/// Guards the NSFW list with a PIN. Each screen has its own instance, so each one opens and closes on its own;
/// the failures are shared through the repository, which is read on every use.
/// </summary>
public class NsfwLock(IPinRepository pins, ISettingsRepository settings, TimeProvider clock)
{
    public const int MinLength = 4, MaxLength = 8;

    private const int Iterations = 600_000, SaltSize = 16, HashSize = 32;

    public static bool IsValidPin(string pin) => pin.Length is >= MinLength and <= MaxLength && pin.All(char.IsAsciiDigit);

    public bool HasPin => pins.Get() is not null;

    public bool IsOpen { get; private set; }

    /// <summary>Seconds left before a PIN is accepted again; 0 when it is not blocked.</summary>
    public int SecondsBlocked =>
        pins.Get() is { } state && BlockedUntil(state) is { } until ? (int)Math.Ceiling((until - Now).TotalSeconds) : 0;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Only for the first PIN; <see cref="Change"/> replaces an existing one.</summary>
    public PinResult Create(string pin, string repeated)
    {
        if (HasPin) return PinResult.Invalid;
        var result = Check(pin, repeated);
        if (result != PinResult.Ok) return result;
        Store(pin);
        IsOpen = true;
        return PinResult.Ok;
    }

    public PinResult Open(string pin)
    {
        var result = Verify(pin);
        IsOpen = result == PinResult.Ok;
        return result;
    }

    public void Close() => IsOpen = false;

    public PinResult Change(string current, string pin, string repeated)
    {
        var result = Check(pin, repeated);
        if (result != PinResult.Ok) return result;
        result = Verify(current);
        if (result == PinResult.Ok) Store(pin);
        return result;
    }

    public PinResult Remove(string current)
    {
        var result = Verify(current);
        if (result != PinResult.Ok) return result;
        pins.Delete();
        Close();
        return PinResult.Ok;
    }

    private static PinResult Check(string pin, string repeated)
    {
        if (!IsValidPin(pin)) return PinResult.Invalid;
        return pin == repeated ? PinResult.Ok : PinResult.Mismatch;
    }

    private PinResult Verify(string pin)
    {
        if (pins.Get() is not { } state) return PinResult.Invalid;
        if (BlockedUntil(state) is not null) return PinResult.Blocked;

        if (CryptographicOperations.FixedTimeEquals(Hash(pin, state.Salt, state.Iterations), state.Hash))
        {
            if (state.FailedAttempts > 0 || state.LockedUntil is not null) pins.Save(state with { FailedAttempts = 0, LockedUntil = null });
            return PinResult.Ok;
        }

        var limits = settings.Get();
        var failures = state.FailedAttempts + 1;
        if (failures < limits.MaxPinAttempts)
        {
            pins.Save(state with { FailedAttempts = failures, LockedUntil = null });
            return PinResult.Wrong;
        }

        pins.Save(state with { FailedAttempts = 0, LockedUntil = Now.AddSeconds(limits.PinWaitSeconds) });
        return PinResult.Blocked;
    }

    /// <summary>When the block ends, or null. A clock moved back never makes it longer than the wait.</summary>
    private DateTime? BlockedUntil(PinState state)
    {
        if (state.LockedUntil is not { } until || until <= Now) return null;
        var latest = Now.AddSeconds(settings.Get().PinWaitSeconds);
        if (until <= latest) return until;
        pins.Save(state with { LockedUntil = latest });
        return latest;
    }

    private void Store(string pin)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        pins.Save(new PinState(Hash(pin, salt, Iterations), salt, Iterations, 0, null));
    }

    private static byte[] Hash(string pin, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(pin, salt, iterations, HashAlgorithmName.SHA256, HashSize);
}
