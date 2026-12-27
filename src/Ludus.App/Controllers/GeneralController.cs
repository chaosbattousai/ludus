using Ludus.Domain;

namespace Ludus.App.Controllers;

/// <summary>The single row of settings. Saving returns the message to show, or null when it went well.</summary>
public class GeneralController(ISettingsRepository settings, NsfwLock nsfwLock, StartupRegistration startup, IReadOnlyList<Language> languages)
{
    internal static string PinNeeded => Texts.Get("pin.needed");

    public event Action? Changed;

    public IReadOnlyList<Language> Languages => languages;

    public AppSettings Get() => settings.Get();

    public string? Save(AppSettings edited)
    {
        if (SettingsRules.Validate(edited) is { } message) return message;
        if (SettingsRules.RequiresPin(settings.Get(), edited) && nsfwLock is { HasPin: true, IsOpen: false }) return PinNeeded;

        startup.Apply(edited.StartWithWindows);
        settings.Save(edited);
        Changed?.Invoke();
        return null;
    }

    /// <summary>
    /// The screen shows another monitor while the saved one is off, and the language of Windows while the file of the
    /// saved one is missing. Saving something else must not forget the saved one.
    /// </summary>
    /// <param name="shown">The one the screen selected by itself.</param>
    public static string? ChoiceToSave(string? saved, string? shown, string? selected) =>
        selected == shown ? saved : selected;

    public string? Restore() => Save(settings.GetDefaults());
}
