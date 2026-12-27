using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>The PIN in the settings window. Every method returns the message to show, or null when it went well.</summary>
public class PinController(NsfwLock nsfwLock)
{
    public bool HasPin => nsfwLock.HasPin;

    public bool IsOpen => nsfwLock.IsOpen;

    public string? Unlock(string pin) => Message(nsfwLock.Open(pin), nsfwLock);

    public string? Create(string pin, string repeated) => Message(nsfwLock.Create(pin, repeated), nsfwLock);

    public string? Change(string current, string pin, string repeated) => Message(nsfwLock.Change(current, pin, repeated), nsfwLock);

    public string? Remove(string current) => Message(nsfwLock.Remove(current), nsfwLock);

    public void Lock() => nsfwLock.Close();

    internal static string? Message(PinResult result, NsfwLock nsfwLock) => result switch
    {
        PinResult.Ok => null,
        PinResult.Wrong => Texts.Get("pin.wrong"),
        PinResult.Blocked => Texts.Format("pin.wait_now", nsfwLock.SecondsBlocked),
        PinResult.Mismatch => Texts.Get("pin.mismatch"),
        _ => Texts.Format("pin.invalid", NsfwLock.MinLength, NsfwLock.MaxLength)
    };
}
