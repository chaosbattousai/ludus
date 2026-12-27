using Ludus.App.Controllers;
using Ludus.Data;
using Ludus.Domain;

namespace Ludus.Tests;

/// <summary>Games, folders and platforms of the settings window, on a real database.</summary>
public sealed class LibraryControllersTests : IDisposable
{
    private const long Steam = 1, None = 2;

    private sealed class CountingSync : ILibrarySync
    {
        public int Runs { get; private set; }
        public Action? Before { get; set; }
        public Task Run(Action onChange)
        {
            Before?.Invoke();
            Runs++;
            return Task.CompletedTask;
        }
    }

    private readonly TempDatabase _temp = new();
    private readonly TempFolder _files = new();
    private readonly GameRepository _games;
    private readonly LibraryFolderRepository _folders;
    private readonly PlatformRepository _platforms;
    private readonly CoverFiles _covers;
    private sealed class FakeLinks : IImageLinks
    {
        public Task<byte[]?> Fetch(string link, CancellationToken ct) => Task.FromResult(link == "good" ? Images.Png(5) : null);
    }

    private readonly FakeLinks _links = new();
    private readonly CountingSync _sync = new();
    private readonly string _program;
    private bool _isUnlocked;

    public LibraryControllersTests()
    {
        _games = new GameRepository(_temp.Database);
        _folders = new LibraryFolderRepository(_temp.Database);
        _platforms = new PlatformRepository(_temp.Database);
        _covers = new CoverFiles(_files.Path("covers"), () => null);
        _program = _files.Write("game.exe", "x");
        Games = new GamesController(_games, _platforms, _covers, _links, () => _isUnlocked, _sync, _ => { });
        Folders = new FoldersController(_folders, _platforms, _sync, _ => { });
        Platforms = new PlatformsController(_platforms, _games, _sync, _ => { });
        Exclusions = new ExclusionsController(new ExcludedProgramRepository(_temp.Database), _sync, _ => { });
    }

    private GamesController Games { get; }
    private FoldersController Folders { get; }
    private ExclusionsController Exclusions { get; }
    private PlatformsController Platforms { get; }

    public void Dispose()
    {
        _temp.Dispose();
        _files.Dispose();
    }

    private GameDraft Draft(string name = "Stray") => new(null, name, _program, null, None, false, false, CoverChoice.Keep, null);

    private long AddSteam(bool installed = true, bool nsfw = false) =>
        _games.Add(Make.SteamGame(0, "Sifu", folder: null, installed: installed, nsfw: nsfw) with { ExternalId = "10" });

    private Game Only => Assert.Single(_games.List());

    private string Library(string name)
    {
        Directory.CreateDirectory(_files.Path(name, "steamapps"));
        return _files.Path(name);
    }

    private string Plain(string name) => Directory.CreateDirectory(_files.Path(name)).FullName;

    private void AddCopied() => _games.Add(Make.FolderGame(0, "Uncharted", _program, folder: null) with { StoreAttemptedAt = DateTime.Now });

    // Games

    [Fact]
    public async Task An_image_from_a_link_becomes_the_cover_of_the_user()
    {
        AddCopied();
        Assert.Null(await Games.FetchImage("bad", default));
        var image = await Games.FetchImage("good", default);

        Assert.Null(Games.Save(Games.Edit(Only) with { Cover = CoverChoice.Image, ImageData = image }));

        Assert.True(Only.IsCoverCustom);
        Assert.Equal(Images.Png(5), File.ReadAllBytes(_covers.PathOf(Only.CoverFile!)));

        Assert.NotNull(Games.Save(Games.Edit(Only) with { Cover = CoverChoice.Image, ImageData = [1, 2] }));
        Assert.Equal(Images.Png(5), File.ReadAllBytes(_covers.PathOf(Only.CoverFile!)));
    }

    [Fact]
    public void A_new_game_can_take_its_cover_from_a_link()
    {
        Assert.Null(Games.Save(Draft() with { Cover = CoverChoice.Image, ImageData = Images.Jpeg(3) }));
        Assert.Equal(Images.Jpeg(3), File.ReadAllBytes(_covers.PathOf(Only.CoverFile!)));
    }

    [Fact]
    public void The_program_of_a_folder_game_can_be_corrected_and_given_back()
    {
        AddCopied();
        var other = _files.Write("u4.exe", "x");
        Assert.True(Games.CanEditProgram(Only));

        Assert.Null(Games.Save(Games.Edit(Only) with { IsHidden = true, Arguments = "-w" }));
        Assert.True(Only is { IsTargetCustom: false, IsHidden: true, LaunchArguments: "-w", PlatformId: None });
        Assert.Equal("Ese programa no existe.", Games.Save(Games.Edit(Only) with { Target = _files.Path("no.exe") }));
        Assert.Equal(_program, Only.LaunchTarget);

        Assert.Null(Games.Save(Games.Edit(Only) with { Target = $"\"{other}\"" }));
        Assert.True(Only.IsTargetCustom);
        Assert.Equal(other, Only.LaunchTarget);

        // Without a program the next scan searches for it.
        _sync.Before = () => Assert.True(Only is { IsTargetCustom: false, LaunchTarget: "" });
        Assert.Null(Games.Save(Games.Edit(Only) with { Target = " " }));
        Assert.True(Only is { IsTargetCustom: false, LaunchTarget: "" });
        Assert.Equal(3, _sync.Runs);
    }

    [Fact]
    public void A_program_that_is_gone_does_not_stop_other_changes_of_a_folder_game()
    {
        AddCopied();
        _games.Update(Only with { LaunchTarget = @"Z:\gone.exe", IsTargetCustom = true });
        Assert.Null(Games.Save(Games.Edit(Only) with { IsHidden = true }));
        Assert.True(Only is { IsHidden: true, IsTargetCustom: true, LaunchTarget: @"Z:\gone.exe" });
    }

    [Fact]
    public void A_scan_that_changed_the_program_while_the_form_was_open_is_kept()
    {
        AddCopied();
        var open = Games.Edit(Only);
        _games.Modify(Only.Id, g => g with { LaunchTarget = @"J:\new.exe" });
        Assert.Null(Games.Save(open with { IsHidden = true }));
        Assert.True(Only is { IsHidden: true, IsTargetCustom: false, LaunchTarget: @"J:\new.exe" });
    }

    [Fact]
    public void A_new_name_of_a_folder_game_is_looked_up_again()
    {
        AddCopied();
        Games.Save(Games.Edit(Only) with { IsHidden = true });
        Assert.NotNull(Only.StoreAttemptedAt);
        Games.Save(Games.Edit(Only) with { Name = "Uncharted 4" });
        Assert.True(Only is { StoreAttemptedAt: null, IsNameCustom: true, IsTargetCustom: false });
    }

    [Fact]
    public void A_steam_game_does_not_show_what_it_opens()
    {
        AddSteam();
        Assert.False(Games.CanEditProgram(Only));
        Assert.True(Games.CanEditProgram(null));
        Assert.True(Games.CanEditProgram(Make.ManualGame(1, "x")));
    }

    [Theory]
    [InlineData("xbox", @"shell:AppsFolder\Capcom_8fty0by30jkny!re2")]
    [InlineData("ea", "origin2://game/launch?offerIds=1")]
    [InlineData("ubisoft", "uplay://launch/273/0")]
    public void The_program_of_a_game_of_these_stores_can_be_corrected_and_given_back(string code, string automatic)
    {
        var platform = _platforms.List().Single(p => p.Code == code).Id;
        _games.Add(Make.SteamGame(0, "RE2", folder: null) with { PlatformId = platform, LaunchTarget = automatic });
        Assert.True(Games.CanEditProgram(Only));

        Assert.Null(Games.Save(Games.Edit(Only) with { Target = _program }));
        Assert.True(Only.IsTargetCustom);
        Assert.Equal(_program, Only.LaunchTarget);

        Assert.Null(Games.Save(Games.Edit(Only) with { Target = "" }));
        Assert.True(Only is { IsTargetCustom: false, LaunchTarget: "" });

        // The next scan gives it back.
        ScannedGame scanned = new(Only.ExternalId!, "RE2", automatic, null);
        var (_, updated) = ScanMerger.Merge(_games.List(), [], new ScanOutput([], [new ScannedLibrary(@"J:\XboxGames", true, [scanned])]), platform);
        Assert.Equal(automatic, Assert.Single(updated).LaunchTarget);
    }

    [Theory]
    [InlineData("xboxgames", "xbox")]
    [InlineData("ea games", "ea")]
    [InlineData("ubisoft games", "ubisoft")]
    public void A_folder_named_like_the_ones_of_a_store_belongs_to_it(string name, string code)
    {
        Directory.CreateDirectory(_files.Path(name));
        Assert.Null(Folders.Save(null, _files.Path(name)));
        Assert.Equal(code, _platforms.Get(Folders.List().Single().PlatformId)!.Code);
    }

    [Fact]
    public void A_detected_folder_with_plain_games_can_be_added_by_hand()
    {
        Directory.CreateDirectory(_files.Path("mixed"));
        var ubisoft = _platforms.List().Single(p => p.Code == "ubisoft").Id;
        _folders.Add(new LibraryFolder(0, ubisoft, _files.Path("mixed"), true, true));

        Assert.Null(Folders.Save(null, _files.Path("mixed")));

        Assert.Equal((None, false), Assert.Single(Folders.List()) is var f ? (f.PlatformId, f.IsDetected) : default);
        Assert.Equal("Esa carpeta ya está.", Folders.Save(null, _files.Path("mixed")));
    }

    [Fact]
    public void The_own_folder_of_a_store_is_not_added_again()
    {
        Directory.CreateDirectory(_files.Path("Ubisoft Games"));
        var ubisoft = _platforms.List().Single(p => p.Code == "ubisoft").Id;
        _folders.Add(new LibraryFolder(0, ubisoft, _files.Path("Ubisoft Games"), true, true));

        Assert.Equal("Esa carpeta ya está.", Folders.Save(null, _files.Path("Ubisoft Games")));
    }

    // Exclusions

    [Fact]
    public void An_excluded_text_is_added_edited_and_deleted_and_each_change_updates()
    {
        Assert.Null(Exclusions.Save(null, " editor "));
        var added = Exclusions.List().Single(e => e.Text == "editor");
        Assert.Null(Exclusions.Save(added.Id, "EDITOR"));
        Assert.Null(Exclusions.Save(added.Id, "config"));
        Assert.Contains(added with { Text = "config" }, Exclusions.List());
        Exclusions.Delete(added.Id);
        Assert.Equal(17, Exclusions.List().Count);
        Assert.Equal(4, _sync.Runs);
    }

    [Fact]
    public void An_excluded_text_cannot_be_empty_nor_repeated()
    {
        Assert.Equal("Falta el texto.", Exclusions.Save(null, "  "));
        Assert.Equal("Ese texto ya está.", Exclusions.Save(null, "SETUP"));
        Assert.Equal(17, Exclusions.List().Count);
        Assert.Equal(0, _sync.Runs);
    }

    [Fact]
    public void A_game_by_hand_is_added_listed_edited_and_deleted()
    {
        Assert.Null(Games.Save(Draft() with { Arguments = " -w ", Name = " Stray " }));
        Assert.True(Only is { Name: "Stray", LaunchArguments: "-w", IsDetected: false, IsInstalled: true, IsNsfwDecided: true, PlatformId: None });
        var row = Assert.Single(Games.List());
        Assert.Equal("Sin plataforma", row.PlatformName);

        Assert.Null(Games.Save(Games.Edit(row.Game) with { Name = "Stray 2", IsHidden = true, Arguments = "" }));
        Assert.True(Only is { Name: "Stray 2", IsHidden: true, LaunchArguments: null });

        Assert.Null(Games.Delete(Only.Id));
        Assert.Empty(_games.List());
        Assert.Equal(2, _sync.Runs);
    }

    [Fact]
    public void A_game_needs_a_name_and_something_to_open()
    {
        Assert.Equal("Falta el nombre.", Games.Save(Draft(" ")));
        foreach (var target in new[] { "", "game.exe", _files.Path("no.exe"), "nothing", "file:///c:/x" })
        {
            Assert.Equal("Ese programa no existe.", Games.Save(Draft() with { Target = target }));
        }

        Assert.Empty(_games.List());
        Assert.Null(Games.Save(Draft() with { Target = "https://play.example/x" }));
        Assert.Null(Games.Save(Draft() with { Target = "\"" + _program + "\"" }));
        Assert.Equal(_program, _games.List()[1].LaunchTarget);
    }

    [Fact]
    public void An_installed_steam_game_is_hidden_not_deleted()
    {
        var id = AddSteam();
        Assert.Equal("Está instalado; ocúltalo.", Games.Delete(id));
        Assert.Single(_games.List());
        _games.Update(Only with { IsInstalled = false });
        Assert.Null(Games.Delete(id));
        Assert.Empty(_games.List());
    }

    [Fact]
    public void The_name_of_a_steam_game_can_be_edited_and_given_back()
    {
        AddSteam();
        Games.Save(Games.Edit(Only) with { Name = "Mi Sifu" });
        Assert.True(Only is { Name: "Mi Sifu", IsNameCustom: true });
        Assert.Null(Games.Save(Games.Edit(Only) with { Name = "" }));
        Assert.True(Only is { Name: "Mi Sifu", IsNameCustom: false });
        Assert.Equal(2, _sync.Runs);
    }

    [Fact]
    public void Saving_a_steam_game_without_touching_the_name_does_not_make_it_custom_nor_change_what_it_opens()
    {
        AddSteam();
        Assert.Null(Games.Save(Games.Edit(Only) with { IsHidden = true, Target = "x", PlatformId = None }));
        Assert.True(Only is { IsNameCustom: false, IsHidden: true, PlatformId: Steam, IsNsfwDecided: false });
        Assert.StartsWith("steam://", Only.LaunchTarget);
    }

    [Fact]
    public void A_chosen_image_stays_and_automatic_looks_it_up_again()
    {
        var image = _files.Write("a.jpg", Images.Jpeg(7));
        Assert.Null(Games.Save(Draft() with { Cover = CoverChoice.Image, ImagePath = image }));
        Assert.True(Only.IsCoverCustom);
        var file = _covers.PathOf(Only.CoverFile!);
        Assert.Equal(Images.Jpeg(7), File.ReadAllBytes(file));

        _games.Update(Only with { StoreAttemptedAt = DateTime.Now });
        _sync.Before = () => Assert.True(Only is { CoverFile: null, IsCoverCustom: false, StoreAttemptedAt: null });
        var runs = _sync.Runs;
        Assert.Null(Games.Save(Games.Edit(Only) with { Cover = CoverChoice.Automatic }));
        Assert.Equal(runs + 1, _sync.Runs);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void A_file_that_is_not_an_image_saves_nothing()
    {
        Assert.Equal("Usa una imagen JPG o PNG de hasta 10 MB.", Games.Save(Draft() with { Cover = CoverChoice.Image, ImagePath = _program }));
        Assert.Empty(_games.List());
        Games.Save(Draft());
        Assert.NotNull(Games.Save(Games.Edit(Only) with { Name = "Other", Cover = CoverChoice.Image, ImagePath = _program }));
        Assert.Equal("Stray", Only.Name);
    }

    [Fact]
    public void Deleting_a_game_deletes_its_cover()
    {
        Games.Save(Draft() with { Cover = CoverChoice.Image, ImagePath = _files.Write("a.png", Images.Png()) });
        var file = _covers.PathOf(Only.CoverFile!);
        Games.Delete(Only.Id);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void A_nsfw_game_added_while_locked_is_marked_before_any_lookup_and_not_listed()
    {
        _sync.Before = () => Assert.True(Only is { IsNsfw: true, IsNsfwDecided: true });
        Assert.Null(Games.Save(Draft("Secret") with { IsNsfw = true }));
        Assert.Equal(1, _sync.Runs);
        Assert.Empty(Games.List());
        _isUnlocked = true;
        Assert.Single(Games.List());
    }

    [Fact]
    public void Removing_the_mark_needs_the_open_lock()
    {
        AddSteam(nsfw: true);
        Assert.Equal("Primero escribe el PIN.", Games.Save(Games.Edit(Only) with { IsNsfw = false }));
        Assert.True(Only.IsNsfw);
        _isUnlocked = true;
        Assert.Null(Games.Save(Games.Edit(Only) with { IsNsfw = false }));
        Assert.True(Only is { IsNsfw: false, IsNsfwDecided: true });
    }

    [Fact]
    public void A_mark_made_while_the_form_was_open_is_kept()
    {
        AddSteam();
        _isUnlocked = true;
        var open = Games.Edit(Only);
        _games.Modify(Only.Id, g => g with { IsNsfw = true, IsNsfwDecided = true });
        Assert.Null(Games.Save(open with { IsHidden = true }));
        Assert.True(Only is { IsNsfw: true, IsHidden: true });
    }

    [Fact]
    public void A_new_name_by_hand_without_cover_is_looked_up_again()
    {
        Games.Save(Draft());
        _games.Update(Only with { StoreAttemptedAt = DateTime.Now });
        Games.Save(Games.Edit(Only) with { IsHidden = true });
        Assert.NotNull(Only.StoreAttemptedAt);
        Games.Save(Games.Edit(Only) with { Name = "SunnyCafe" });
        Assert.Null(Only.StoreAttemptedAt);
    }

    // Folders

    [Fact]
    public void A_folder_is_added_listed_edited_disabled_and_deleted()
    {
        Assert.Null(Folders.Save(null, Library("one") + @"\"));
        var folder = Assert.Single(Folders.List());
        Assert.True(folder is { IsEnabled: true, IsDetected: false, PlatformId: Steam });
        Assert.Equal(_files.Path("one"), folder.Path);
        Assert.Null(Folders.Save(folder.Id, Library("two")));
        Assert.Equal(_files.Path("two"), Folders.List()[0].Path);
        Folders.SetEnabled(folder.Id, false);
        Assert.False(Folders.List()[0].IsEnabled);
        Assert.Null(Folders.Delete(folder.Id));
        Assert.Empty(Folders.List());
        Assert.Equal(4, _sync.Runs);
    }

    [Fact]
    public void A_folder_with_steamapps_is_of_steam_and_any_other_has_no_platform()
    {
        Assert.Null(Folders.Save(null, Library("one")));
        Assert.Null(Folders.Save(null, Plain("plain")));
        Assert.Equal([(_files.Path("one"), Steam), (_files.Path("plain"), None)], Folders.List().Select(f => (f.Path, f.PlatformId)));

        Assert.Null(Folders.Save(Folders.List()[0].Id, Plain("other")));
        Assert.Null(Folders.Save(Folders.List()[1].Id, Library("two")));
        Assert.Equal([(_files.Path("other"), None), (_files.Path("two"), Steam)], Folders.List().Select(f => (f.Path, f.PlatformId)));
    }

    [Fact]
    public void The_games_of_a_folder_that_changes_platform_no_longer_belong_to_it()
    {
        Folders.Save(null, Plain("plain"));
        Folders.SetEnabled(Folders.List()[0].Id, false);
        _games.Add(Make.FolderGame(0, "A", _program, folder: Folders.List()[0].Id));
        Assert.Null(Folders.Save(Folders.List()[0].Id, Library("one")));
        Assert.Null(Only.LibraryFolderId);
        Assert.False(Assert.Single(Folders.List()).IsEnabled);
    }

    [Fact]
    public void A_folder_cannot_be_a_drive_nor_overlap_another()
    {
        Assert.Equal("Elige una carpeta, no el disco.", Folders.Save(null, Path.GetPathRoot(_files.Root)!));
        Folders.Save(null, Plain(@"games\pc"));
        Assert.Equal("Se cruza con otra carpeta.", Folders.Save(null, Plain(@"games\pc\inside")));
        Assert.Equal("Se cruza con otra carpeta.", Folders.Save(null, _files.Path("games").ToUpperInvariant()));
        Assert.Null(Folders.Save(null, Plain(@"games\pc 2")));
        // It may move inside itself: only the others count.
        Assert.Null(Folders.Save(Folders.List()[0].Id, _files.Path("games", "pc", "inside")));
    }

    [Fact]
    public void A_folder_must_exist_and_not_be_known_yet()
    {
        Assert.Equal("Esa carpeta no existe.", Folders.Save(null, _files.Path("missing")));
        Folders.Save(null, Library("one"));
        Assert.Equal("Esa carpeta ya está.", Folders.Save(null, _files.Path("one").ToUpperInvariant() + @"\"));
        Assert.Null(Folders.Save(Folders.List()[0].Id, _files.Path("one")));
    }

    [Fact]
    public void A_detected_folder_is_only_disabled()
    {
        var id = _folders.Add(new LibraryFolder(0, Steam, @"J:\Steam", true, true));
        Assert.Equal("Se detecta sola; desactívala.", Folders.Delete(id));
        Assert.Equal("Se detecta sola; desactívala.", Folders.Save(id, Library("one")));
        Folders.SetEnabled(id, false);
        Assert.False(_folders.Get(id)!.IsEnabled);
    }

    // Platforms

    [Fact]
    public void A_platform_is_added_listed_renamed_disabled_and_deleted()
    {
        Assert.Null(Platforms.Save(null, " GOG "));
        Assert.Null(Platforms.Save(null, "Itch"));
        var gog = Platforms.List().Single(p => p.Name == "GOG");
        Assert.False(gog.IsBuiltIn);
        Assert.Null(Platforms.Save(gog.Id, "GOG Galaxy"));
        Platforms.SetEnabled(gog.Id, false);
        Assert.True(_platforms.Get(gog.Id) is { Name: "GOG Galaxy", IsEnabled: false });
        Assert.Null(Platforms.Delete(gog.Id));
        Assert.Null(_platforms.Get(gog.Id));
    }

    [Fact]
    public void A_platform_needs_its_own_name()
    {
        Assert.Equal("Falta el nombre.", Platforms.Save(null, "  "));
        Assert.Equal("Ese nombre ya está.", Platforms.Save(null, "steam"));
        Assert.Null(Platforms.Save(Steam, "STEAM"));
    }

    [Fact]
    public void Built_in_platforms_and_those_with_games_are_not_deleted()
    {
        Assert.Equal("Steam no se puede eliminar.", Platforms.Delete(Steam));
        Platforms.Save(null, "GOG");
        var gog = Platforms.List().Single(p => p.Name == "GOG").Id;
        Games.Save(Draft() with { PlatformId = gog });
        Assert.Equal("Tiene juegos.", Platforms.Delete(gog));
    }

    [Fact]
    public async Task A_failed_lookup_is_logged_and_the_change_stays()
    {
        var errors = new List<Exception>();
        _sync.Before = () => throw new InvalidOperationException();
        var games = new GamesController(_games, _platforms, _covers, _links, () => false, _sync, errors.Add);
        Assert.Null(games.Save(Draft()));
        await Task.Yield();
        Assert.Single(errors);
        Assert.Single(_games.List());
    }

    [Fact]
    public void The_platform_without_a_name_is_named_by_the_program_until_the_user_renames_it()
    {
        var none = Platforms.List().Single(p => p.Code == "none");
        Assert.Equal("Sin plataforma", none.Title);
        Assert.Equal("Ese nombre ya está.", Platforms.Save(null, "sin plataforma"));

        // The box of the screen has the name that is shown: saving it as it is does not fix the language.
        Assert.Null(Platforms.Save(none.Id, "Sin plataforma"));
        Assert.Equal("", Platforms.List().Single(p => p.Code == "none").Name);

        Assert.Null(Platforms.Save(none.Id, "Mis juegos"));
        Assert.Equal("Mis juegos", Platforms.List().Single(p => p.Code == "none").Title);
    }
}
