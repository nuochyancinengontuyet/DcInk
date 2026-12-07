using System.Windows;

namespace DcInk;

public partial class RenamePageDialog : Window
{
    public string PageTitle => TitleTextBox.Text.Trim();

    public RenamePageDialog(string currentTitle)
    {
        InitializeComponent();
        TitleTextBox.Text = currentTitle;
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowBackdrop(this, ThemeManager.IsDarkActive);
        Loaded += (_, _) =>
        {
            TitleTextBox.Focus();
            TitleTextBox.SelectAll();
        };
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TitleTextBox.Text))
        {
            TitleTextBox.Focus();
            return;
        }

        DialogResult = true;
    }
}
