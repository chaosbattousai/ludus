using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Navigation;
using Ludus.Domain;

namespace Ludus.App.Views;

/// <summary>What the program is, which version runs and who made it.</summary>
public partial class AboutWindow : Window
{
    private readonly AboutInfo _about;
    private readonly string _author;

    public AboutWindow(AboutInfo about, string motto, string author)
    {
        Palette.Dress(this);
        InitializeComponent();
        (_about, _author) = (about, author);
        MottoText.Text = motto;
        VersionText.Text = about.Version;
        CommitText.Text = about.Commit;
        CommitText.Visibility = CommitLabel.Visibility = about.Commit is null ? Visibility.Collapsed : Visibility.Visible;
        DotNetText.Text = about.DotNet;
        WindowsText.Text = about.Windows;
        ShowAuthor();
        Texts.Current.Changed += ShowAuthor;
    }

    protected override void OnClosed(EventArgs e)
    {
        Texts.Current.Changed -= ShowAuthor;
        base.OnClosed(e);
    }

    private void ShowAuthor() => AuthorText.Text = Texts.Format("about.made_by", _author);

    private void OnLink(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        Try(() => Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true })?.Dispose(), Texts.Get("about.link_failed"));
    }

    private void OnCopy(object sender, RoutedEventArgs e) => Try(() => Clipboard.SetDataObject(_about.ToText(), true), Texts.Get("about.copy_failed"));

    /// <summary>Another program may hold the clipboard, and there may be no browser.</summary>
    private void Try(Action action, string message)
    {
        try
        {
            action();
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
