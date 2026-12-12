using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DcInk;

public partial class PageFinderWindow : Window
{
    private sealed record Entry(NotebookPage Page, int Number, string SearchTitle);

    private readonly Entry[] _entries;
    public NotebookPage? SelectedPage => (Results.SelectedItem as Entry)?.Page;

    public PageFinderWindow(IEnumerable<NotebookPage> pages, NotebookPage? activePage)
    {
        InitializeComponent();
        _entries = pages.Select((page, i) => new Entry(page, i + 1, Fold(page.Title))).ToArray();
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowBackdrop(this, ThemeManager.IsDarkActive);
        Loaded += (_, _) =>
        {
            Query.Focus();
            RefreshResults(activePage);
        };
        Query.TextChanged += (_, _) => RefreshResults();
        FavoritesOnly.Click += (_, _) => RefreshResults(SelectedPage);
    }

    private static string Fold(string value)
    {
        // Vietnamese đ is a separate letter rather than a combining accent.
        var normalized = value.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                result.Append(ch);
            }
        }

        return result.ToString();
    }

    private void RefreshResults(NotebookPage? preferred = null)
    {
        var query = Fold(Query.Text.Trim());
        var favorites = FavoritesOnly.IsChecked == true;
        int.TryParse(query.TrimStart('#'), out var number);
        var matches = _entries.Where(entry =>
            (!favorites || entry.Page.IsFavorite) &&
            (entry.Number == number || entry.SearchTitle.Contains(query, StringComparison.Ordinal))).ToList();

        Results.ItemsSource = matches;
        ResultCount.Text = $"{matches.Count} trang";
        EmptyMessage.Visibility = matches.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyMessage.Text = favorites && query.Length == 0
            ? "Chưa có trang yêu thích.\nMở menu của một trang và chọn “Thêm vào yêu thích”."
            : "Không tìm thấy trang phù hợp.";

        if (matches.Count > 0)
        {
            var selected = matches.FirstOrDefault(entry => entry.Number == number)
                ?? matches.FirstOrDefault(entry => entry.Page == preferred)
                ?? matches[0];
            Results.SelectedItem = selected;
            Results.ScrollIntoView(selected);
        }
    }

    private void Result_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem { IsSelected: true })
        {
            e.Handled = true;
            DialogResult = true;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                DialogResult = false;
                break;
            case Key.Enter when SelectedPage is not null:
                DialogResult = true;
                break;
            case Key.Up or Key.Down when Results.Items.Count > 0:
                var step = e.Key == Key.Up ? -1 : 1;
                Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + step, 0, Results.Items.Count - 1);
                Results.ScrollIntoView(Results.SelectedItem);
                break;
            case Key.F when Keyboard.Modifiers == ModifierKeys.Control:
                Query.Focus();
                Query.SelectAll();
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
