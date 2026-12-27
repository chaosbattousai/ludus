using System.Diagnostics;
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
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        e.Handled = true;
    }

    private void OnCopy(object sender, RoutedEventArgs e) => Clipboard.SetDataObject(_about.ToText(), true);

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
