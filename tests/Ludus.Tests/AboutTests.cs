using System.Windows;
using Ludus.App.Views;
using Ludus.Domain;

namespace Ludus.Tests;

public class AboutTests
{
    [Theory]
    [InlineData("0.1.0-alpha.3+aea930f0123456789012345678901234567890ab", "0.1.0-alpha.3", "aea930f")]
    [InlineData("1.0.0+abc", "1.0.0", "abc")]
    [InlineData("1.0.0+", "1.0.0", null)]
    [InlineData("1.0.0", "1.0.0", null)]
    public void The_build_says_its_version_and_its_commit(string build, string version, string? commit)
    {
        var about = AboutInfo.Of(build, "10.0.1", "10.0.26300");
        Assert.Equal((version, commit), (about.Version, about.Commit));
    }

    [Fact]
    public void The_copy_has_one_line_for_each_value() =>
        Assert.Equal(
            string.Join(Environment.NewLine, "Ludus", "Versión: 0.1.0", "Commit: aea930f", ".NET: 10.0.1", "Windows: 10.0.26300"),
            AboutInfo.Of("0.1.0+aea930f", "10.0.1", "10.0.26300").ToText());

    [Fact]
    public void The_copy_of_a_build_without_commit_does_not_name_it() =>
        Assert.DoesNotContain("Commit", AboutInfo.Of("0.1.0", "10.0.1", "10.0.26300").ToText());

    [Theory]
    [InlineData("0.1.0+aea930f", Visibility.Visible)]
    [InlineData("0.1.0", Visibility.Collapsed)]
    public void The_window_opens_and_shows_the_commit_only_when_there_is_one(string build, Visibility expected)
    {
        Visibility? shown = null;
        Exception? error = null;
        // The windows need a thread of their own kind.
        var thread = new Thread(() =>
        {
            try
            {
                var window = new AboutWindow(AboutInfo.Of(build, "10.0.1", "10.0.26300"), "motto", "author");
                shown = window.CommitText.Visibility;
                window.Close();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
        Assert.Equal(expected, shown);
    }
}
