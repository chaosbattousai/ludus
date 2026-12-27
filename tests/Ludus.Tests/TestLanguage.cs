using System.Runtime.CompilerServices;
using Ludus.Data.Localization;
using Ludus.Domain;

namespace Ludus.Tests;

/// <summary>The tests expect the messages in Spanish, whatever the language of Windows.</summary>
internal static class TestLanguage
{
    [ModuleInitializer]
    public static void Use()
    {
        var languages = new LanguageFiles("", ex => throw ex).List();
        Texts.Current.Use(languages.Single(l => l.Code == "es"), languages.Single(l => l.Code == Languages.Fallback));
    }
}
