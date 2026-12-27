using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Ludus.App.Interop;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.Tests;

public sealed class ThemeTests : IDisposable
{
    private readonly string _key = @"Software\Ludus.Tests\" + Guid.NewGuid().ToString("N");

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);

    [Theory]
    [InlineData(null, true, Theme.Light)]
    [InlineData(null, false, Theme.Dark)]
    [InlineData(Theme.Dark, true, Theme.Dark)]
    [InlineData(Theme.Light, false, Theme.Light)]
    public void The_one_chosen_wins_over_the_one_of_Windows(Theme? saved, bool windowsIsLight, Theme expected) =>
        Assert.Equal(expected, Themes.Choose(saved, windowsIsLight));

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(null, true)]
    [InlineData("0", true)]
    public void Windows_is_light_unless_it_says_otherwise(object? value, bool expected)
    {
        if (value is not null)
        {
            using var key = Registry.CurrentUser.CreateSubKey(_key);
            key.SetValue("AppsUseLightTheme", value);
        }

        Assert.Equal(expected, WindowsTheme.IsLight(_key));
    }

    [Fact]
    public void Both_palettes_have_the_colors_that_the_screens_ask_for()
    {
        var views = Path.Combine(Path.GetDirectoryName(ThisFile())!, @"..\..\src\Ludus.App\Views");
        var light = Keys("Light");
        Assert.NotEmpty(light);
        Assert.Equal(light, Keys("Dark"));
        var used = Directory.EnumerateFiles(views, "*.*", SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\Themes\"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), """(?:DynamicResource |")(Ludus\.[A-Z][A-Za-z]+)[}"]"""))
            .Select(m => m.Groups[1].Value).Distinct().Order();
        Assert.Equal(light, used);

        IEnumerable<string> Keys(string name) => Regex.Matches(File.ReadAllText(Path.Combine(views, "Themes", name + ".xaml")), "x:Key=\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value).Order().ToList();
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
