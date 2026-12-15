using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;

namespace SQLBI.Whiteboard;

public partial class ReadOnlyTextWindow : Window
{
    public ReadOnlyTextWindow(string title, string body)
    {
        InitializeComponent();
        Title = title;
        BodyBox.Text = body;
        BodyBox.CaretIndex = 0;
    }

    public ReadOnlyTextWindow(string title, byte[] rtf)
    {
        InitializeComponent();
        Title = title;
        BodyBox.Visibility = Visibility.Collapsed;
        BodyRich.Visibility = Visibility.Visible;
        using var stream = new MemoryStream(rtf);
        var range = new TextRange(BodyRich.Document.ContentStart, BodyRich.Document.ContentEnd);
        range.Load(stream, DataFormats.Rtf);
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
}