using Ludus.App.Controllers;
using Ludus.Domain;

namespace Ludus.Tests;

public class UpdateControllerTests
{
    private sealed class View : IUpdateView
    {
        public event Action? UpdateRequested;
        public string? Shown { get; private set; }
        public void Click() => UpdateRequested?.Invoke();
        public void ShowUpdate(string? version) => Shown = version;
    }

    private sealed class Releases : IReleases
    {
        public Release? Latest { get; set; }
        public Exception? Failure { get; set; }
        public int Asked { get; private set; }

        public Task<Release?> GetLatest(CancellationToken ct)
        {
            Asked++;
            return Failure is { } failure ? Task.FromException<Release?>(failure) : Task.FromResult(Latest);
        }
    }

    private static readonly Uri Page = new("https://github.com/chaosbattousai/ludus/releases/tag/v0.2.0");
    private readonly View _view = new();
    private readonly Releases _releases = new() { Latest = new Release("0.2.0", Page) };
    private readonly FakeSettings _settings = new();
    private readonly List<Uri> _opened = [];
    private readonly List<Exception> _errors = [];

    private UpdateController New(string current = "0.1.0") => new(_view, _releases, _settings, current, _opened.Add, action => action(), _errors.Add);

    [Fact]
    public async Task A_newer_version_is_told_and_its_page_opens_with_a_click()
    {
        var updates = New();
        _view.Click();
        Assert.Empty(_opened);
        await updates.Check();
        Assert.Equal("0.2.0", _view.Shown);
        _view.Click();
        Assert.Equal([Page], _opened);
    }

    [Theory]
    [InlineData("0.2.0")]
    [InlineData("0.3.0-alpha.1")]
    public async Task The_same_or_an_older_one_is_not(string current)
    {
        await New(current).Check();
        Assert.Null(_view.Shown);
    }

    [Fact]
    public async Task Without_an_answer_what_was_known_stays()
    {
        var updates = New();
        await updates.Check();
        _releases.Latest = null;
        await updates.Check();
        Assert.Equal("0.2.0", _view.Shown);
        _releases.Failure = new InvalidOperationException();
        await updates.Check();
        Assert.Equal(("0.2.0", 1), (_view.Shown, _errors.Count));
    }

    [Fact]
    public async Task Saving_other_settings_asks_nothing()
    {
        var updates = New();
        await updates.Check();
        await updates.ApplySettings();
        Assert.Equal(1, _releases.Asked);
        _settings.Save(_settings.Get() with { CheckUpdates = false });
        await updates.ApplySettings();
        Assert.Equal((null, 1), (_view.Shown, _releases.Asked));
        _settings.Save(_settings.Get() with { CheckUpdates = true });
        await updates.ApplySettings();
        Assert.Equal(("0.2.0", 2), (_view.Shown, _releases.Asked));
    }

    [Fact]
    public async Task Turned_off_it_asks_nothing_and_takes_the_notice_off()
    {
        var updates = New();
        await updates.Check();
        _settings.Save(_settings.Get() with { CheckUpdates = false });
        await updates.Check();
        Assert.Equal((null, 1), (_view.Shown, _releases.Asked));
        _view.Click();
        Assert.Empty(_opened);
    }
}
