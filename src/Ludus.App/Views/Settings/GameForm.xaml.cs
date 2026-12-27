using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Ludus.App.Controllers;
using Ludus.Domain;
using Microsoft.Win32;

namespace Ludus.App.Views.Settings;

public partial class GameForm : Window
{
    private const int PreviewPixels = 460;

    /// <summary>A link written by hand is asked for when the writing stops.</summary>
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(400);

    private readonly GamesController _games;
    private readonly bool _closesWhenLeft;
    private GameDraft _draft;
    private bool _isBusy;
    private CancellationTokenSource? _download;

    /// <param name="game">Null for a new one.</param>
    /// <param name="closesWhenLeft">For a NSFW game opened from the drawer, which locks as soon as it is left too.</param>
    public GameForm(GamesController games, GameDraft draft, Game? game, bool closesWhenLeft = false)
    {
        DarkTheme.Apply(this);
        InitializeComponent();
        (_games, _draft, _closesWhenLeft) = (games, draft, closesWhenLeft);
        NameBox.Text = draft.Name;
        TargetBox.Text = draft.Target;
        ArgumentsBox.Text = draft.Arguments ?? "";
        ShowPlatforms(draft.PlatformId);
        NsfwBox.IsChecked = draft.IsNsfw;
        HiddenBox.IsChecked = draft.IsHidden;
        ProgramFields.Visibility = games.CanEditProgram(game) ? Visibility.Visible : Visibility.Collapsed;
        PlatformFields.Visibility = game is { IsDetected: true } ? Visibility.Collapsed : Visibility.Visible;
        ShowCover(game is null ? null : games.CoverPath(game));
        Loaded += (_, _) => NameBox.Focus();
        Texts.Current.Changed += OnLanguageChanged;
    }

    private void ShowPlatforms(long selected)
    {
        PlatformBox.ItemsSource = _games.ListPlatforms();
        PlatformBox.SelectedValue = selected;
    }

    private void OnLanguageChanged()
    {
        if (PlatformBox.SelectedValue is long selected) ShowPlatforms(selected);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _isBusy = true;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Texts.Current.Changed -= OnLanguageChanged;
        StopDownload();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (_closesWhenLeft && !_isBusy) Close();
    }

    private bool Choose(OpenFileDialog dialog)
    {
        _isBusy = true;
        var isChosen = dialog.ShowDialog(this) == true;
        _isBusy = false;
        return isChosen;
    }

    private void ShowCover(string? path) => CoverPreview.Source = path is null ? null : CoverImage.Load(path, PreviewPixels);

    private void OnFindProgram(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = $"{Texts.Get("game.programs")}|*.exe;*.lnk;*.bat;*.cmd;*.url|{Texts.Get("game.all_files")}|*.*", DereferenceLinks = false };
        if (!Choose(dialog)) return;
        TargetBox.Text = dialog.FileName;
        if (NameBox.Text.Length == 0) NameBox.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
    }

    private void OnFindImage(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = Texts.Get("game.images") + "|*.jpg;*.jpeg;*.png" };
        if (!Choose(dialog)) return;
        _draft = _draft with { Cover = CoverChoice.Image, ImagePath = dialog.FileName, ImageData = null };
        LinkBox.Clear();
        ShowCover(dialog.FileName);
    }

    private void OnAutomatic(object sender, RoutedEventArgs e)
    {
        _draft = _draft with { Cover = CoverChoice.Automatic, ImagePath = null, ImageData = null };
        LinkBox.Clear();
        ShowCover(null);
    }

    private async void OnLink(object sender, TextChangedEventArgs e)
    {
        StopDownload();
        ErrorText.Text = "";
        LinkHint.Visibility = LinkBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var link = LinkBox.Text;
        if (string.IsNullOrWhiteSpace(link)) return;

        var download = _download = new CancellationTokenSource();
        // Saving now would leave the image out.
        SaveButton.IsEnabled = false;
        LinkBusy.Show(true);
        try
        {
            await Task.Delay(TypingPause, download.Token);
            var (image, preview) = await Task.Run(async () =>
            {
                var data = await _games.FetchImage(link, download.Token);
                return (data, data is null ? null : CoverImage.Load(data, PreviewPixels));
            }, download.Token);
            if (download.IsCancellationRequested) return;

            StopDownload();
            if (preview is null)
            {
                ErrorText.Text = GamesController.NoImageInLink;
                return;
            }

            _draft = _draft with { Cover = CoverChoice.Image, ImagePath = null, ImageData = image };
            CoverPreview.Source = preview;
        }
        catch (OperationCanceledException)
        {
            // Another link, another cover or a closed form took its place.
        }
        catch (Exception) when (!download.IsCancellationRequested)
        {
            // Not expected: the form must stay usable, and the app logs it.
            StopDownload();
            ErrorText.Text = GamesController.NoImageInLink;
            throw;
        }
    }

    private void StopDownload()
    {
        _download?.Cancel();
        _download = null;
        LinkBusy.Show(false);
        SaveButton.IsEnabled = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Close();

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var error = _games.Save(_draft with
        {
            Name = NameBox.Text,
            Target = TargetBox.Text,
            Arguments = ArgumentsBox.Text,
            PlatformId = (long)PlatformBox.SelectedValue,
            IsNsfw = NsfwBox.IsChecked == true,
            IsHidden = HiddenBox.IsChecked == true
        });
        ErrorText.Text = error ?? "";
        if (error is null) Close();
    }
}
