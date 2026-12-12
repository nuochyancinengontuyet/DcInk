using System.Windows;
using System.Windows.Controls;

namespace DcInk;

public partial class MainWindow
{
    private void FindPageButton_Click(object sender, RoutedEventArgs e) => OpenPageFinder();

    private void OpenPageFinder()
    {
        CancelShapePreview();
        RefreshDirtyThumbnails();
        var finder = new PageFinderWindow(_pages, _currentPage) { Owner = this };
        if (finder.ShowDialog() == true && finder.SelectedPage is { } page)
        {
            SwitchToPage(page);
            PageListBox.ScrollIntoView(page);
        }
    }

    private void PreparePageActions(ContextMenu menu, NotebookPage? page)
    {
        var index = page is null ? -1 : _pages.IndexOf(page);
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            switch (item.Tag)
            {
                case "Favorite":
                    item.Header = page?.IsFavorite == true ? "Bỏ yêu thích" : "Thêm vào yêu thích";
                    break;
                case "Duplicate":
                    item.IsEnabled = page is { HasLoadError: false };
                    break;
                case "MoveUp":
                    item.IsEnabled = index > 0;
                    break;
                case "MoveDown":
                    item.IsEnabled = index >= 0 && index < _pages.Count - 1;
                    break;
            }
        }
    }

    private void PageMenuFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (GetMenuTargetPage(sender) is { } page)
        {
            page.IsFavorite = !page.IsFavorite;
            _manifestDirty = true;
            ScheduleAutoSave();
            UpdateStatusBar();
        }
    }

    private void PageMenuDuplicate_Click(object sender, RoutedEventArgs e) =>
        DuplicatePage(GetMenuTargetPage(sender));

    private void DuplicatePage(NotebookPage? source)
    {
        if (source is null || !_pages.Contains(source))
        {
            return;
        }

        if (source.HasLoadError)
        {
            MessageBox.Show(this, "Không thể sao chép đầy đủ vì trang có nét vẽ không đọc được.",
                "Nhân bản trang", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var title = $"{source.Title} (bản sao)";
        for (var i = 2; _pages.Any(p => p.Title.Equals(title, StringComparison.OrdinalIgnoreCase)); i++)
        {
            title = $"{source.Title} (bản sao {i})";
        }

        var layers = source.Layers.Select(layer => new PageLayer(
            NotebookStorage.CreateId(), layer.Name, layer.Strokes.Clone(),
            layer.IsVisible, layer.IsLocked, layer.Opacity)).ToList();
        var activeLayer = layers[source.Layers.IndexOf(source.ActiveLayer)];
        var copy = new NotebookPage(NotebookStorage.CreatePageId(), title,
            paperStyle: source.PaperStyle, layers: layers, activeLayerId: activeLayer.Id)
        {
            IsFavorite = source.IsFavorite
        };

        RefreshPageThumbnail(copy);
        _pages.Insert(_pages.IndexOf(source) + 1, copy);
        _dirtyPageIds.Add(copy.Id);
        SwitchToPage(copy);
    }

    private void PageMenuMoveUp_Click(object sender, RoutedEventArgs e) => MovePage(GetMenuTargetPage(sender), -1);

    private void PageMenuMoveDown_Click(object sender, RoutedEventArgs e) => MovePage(GetMenuTargetPage(sender), 1);

    private void MovePage(NotebookPage? page, int offset)
    {
        var index = page is null ? -1 : _pages.IndexOf(page);
        var destination = index + offset;
        if (index < 0 || destination < 0 || destination >= _pages.Count)
        {
            return;
        }

        _pages.Move(index, destination);
        RevealCurrentPage(animate: false);
        PageListBox.ScrollIntoView(_pages[destination]);
        _manifestDirty = true;
        ScheduleAutoSave();
        UpdateStatusBar();
    }
}
