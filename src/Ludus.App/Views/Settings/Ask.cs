using System.Windows;
using Ludus.Domain;

namespace Ludus.App.Views.Settings;

/// <summary>The short questions and messages of the settings.</summary>
internal static class Ask
{
    public static bool ToDelete(DependencyObject from, string name) =>
        MessageBox.Show(Window.GetWindow(from)!, Texts.Format("common.delete_question", name), Texts.Get("common.delete"), MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;

    /// <summary>Shows the message, if there is one.</summary>
    public static void Tell(DependencyObject from, string? message)
    {
        if (message is not null) MessageBox.Show(Window.GetWindow(from)!, message, Texts.Get("settings.title"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
