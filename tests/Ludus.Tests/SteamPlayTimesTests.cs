using System.IO;
using Ludus.Data.Steam;
using Ludus.Domain;

namespace Ludus.Tests;

public sealed class SteamPlayTimesTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Steam => _temp.Path("Steam");

    private static string Text(string apps) => $$"""
        "UserLocalConfigStore"
        {
        	"Broadcast"
        	{
        		"Playtime"		"1"
        	}
        	"Software"
        	{
        		"Valve"
        		{
        			"Steam"
        			{
        				"apps"
        				{
        {{apps}}
        				}
        				"other"
        				{
        					"30"
        					{
        						"Playtime"		"5"
        					}
        				}
        			}
        		}
        	}
        }
        """;

    private static string App(string id, string values) => $"\"{id}\"\n{{\n{values}\n}}\n";

    private string Account(string id, string text, int daysAgo = 0)
    {
        var file = _temp.Write($@"Steam\userdata\{id}\config\localconfig.vdf", text);
        File.SetLastWriteTimeUtc(file, new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc).AddDays(-daysAgo));
        return file;
    }

    [Fact]
    public void The_minutes_of_each_game_come_in_seconds()
    {
        Account("1", Text(
            App("10", "\"cloud\"\n{\n\"Playtime\" \"9\"\n}\n\"LastPlayed\" \"1\"\n\"Playtime\" \"113\"\n\"Playtime2wks\" \"3\"") +
            App("20", "\"LastPlayed\" \"1\"") + App("21", "\"Playtime\" \"many\"")));
        Assert.Equal([new("10", 113 * 60L)], SteamPlayTimes.Read(Steam)!);
    }

    [Fact]
    public void The_case_of_the_keys_does_not_matter()
    {
        Account("1", Text(App("10", "\"playTime\" \"2\"")).Replace("Valve", "valve").Replace("\"apps\"", "\"Apps\""));
        Assert.Equal(120, SteamPlayTimes.Read(Steam)!["10"]);
    }

    [Fact]
    public void Of_several_accounts_the_last_one_used_counts()
    {
        Account("1", Text(App("10", "\"Playtime\" \"1\"")), daysAgo: 3);
        Account("2", Text(App("10", "\"Playtime\" \"2\"")));
        Account("3", Text(App("10", "\"Playtime\" \"3\"")), daysAgo: 1);
        Directory.CreateDirectory(_temp.Path("Steam", "userdata", "4"));
        Assert.Equal(120, SteamPlayTimes.Read(Steam)!["10"]);
    }

    [Fact]
    public void Without_a_file_that_can_be_trusted_nothing_is_known()
    {
        Assert.Null(SteamPlayTimes.Read(Steam));
        var whole = Text(App("10", "\"Playtime\" \"1\""));
        var file = Account("1", whole);
        Assert.NotNull(SteamPlayTimes.Read(Steam));
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Assert.Null(SteamPlayTimes.Read(Steam));
        Account("1", whole[..^3]);
        Assert.Null(SteamPlayTimes.Read(Steam));
    }

    [Fact]
    public void The_scan_brings_them_and_says_nothing_of_a_game_that_is_not_there()
    {
        _temp.Write(@"Steam\steamapps\libraryfolders.vdf", "\"libraryfolders\"\n{\n\"0\"\n{\n\"path\" \"" + Steam.Replace(@"\", @"\\") + "\"\n}\n}");
        foreach (var id in new[] { "10", "20" })
        {
            _temp.Write($@"Steam\steamapps\appmanifest_{id}.acf", $"\"AppState\"\n{{\n\"appid\" \"{id}\"\n\"name\" \"Game\"\n\"StateFlags\" \"4\"\n}}");
        }

        Account("1", Text(App("10", "\"Playtime\" \"1\"")));
        var games = new SteamScanner(() => Steam).Scan([], []).Libraries.Single().Games;
        Assert.Equal([("10", 60L), ("20", null)], games.OrderBy(g => g.ExternalId).Select(g => (g.ExternalId, g.PlaySeconds)));
    }
}
