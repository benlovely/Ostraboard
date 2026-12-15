using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Navigation;
using SQLBI.Whiteboard.Localization;

namespace SQLBI.Whiteboard;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        var version = AppVersion.Informational;
        VersionLabel.Text = UiStrings.Format("About_Version", version);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void SiteLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
        {
            UseShellExecute = true,
        });
        e.Handled = true;
    }

    private void LicenseLink_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ReadOnlyTextWindow(
            UiStrings.Get("About_License"),
            EmbeddedAssets.ReadUtf8Text("License.txt"));
        dialog.Owner = this;
        dialog.ShowDialog();
        e.Handled = true;
    }
}
