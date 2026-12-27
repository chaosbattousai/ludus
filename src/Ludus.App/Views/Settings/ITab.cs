namespace Ludus.App.Views.Settings;

/// <summary>One tab of the settings window.</summary>
public interface ITab
{
    /// <summary>Reads its data again; called when the tab is shown and when something it lists changed.</summary>
    void Reload();
}

/// <summary>A tab that lists what a scan may change. The others keep what the user is typing.</summary>
public interface ILibraryTab : ITab;
