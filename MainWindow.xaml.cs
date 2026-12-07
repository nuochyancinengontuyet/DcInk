using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DcInk;

public partial class MainWindow : Window
{
    private const int PageWidth = 1200;
    private const int PageHeight = 840;

    private enum ToolMode
    {
        Pen,
        Highlighter,
        StrokeEraser,
        PointEraser
    }

    private readonly ObservableCollection<NotebookPage> _pages = [];
    private readonly HashSet<string> _dirtyPageIds = [];
    private readonly DispatcherTimer _autoSaveTimer;

    private NotebookPage? _currentPage;
    private ToolMode _currentTool = ToolMode.Pen;
    private Color _penColor = (Color)ColorConverter.ConvertFromString("#1F242D");
    private Color _highlighterColor = (Color)ColorConverter.ConvertFromString("#FACC15");
    private double _penSize = 3;
    private double _highlighterSize = 18;
    private double _eraserSize = 16;
    private bool _isApplyingHistory;
    private bool _isSwitchingPage;
    private bool _manifestDirty;

    public MainWindow()
    {
        InitializeComponent();

        _autoSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        _autoSaveTimer.Tick += AutoSaveTimer_Tick;

        PageListBox.ItemsSource = _pages;

        LoadNotebook();
        ApplyDrawingAttributes();
        UpdateStylusDeviceStatus();
        UpdateStatusBar();
    }

    private void LoadNotebook()
    {
        var state = NotebookStorage.Load();
        _pages.Clear();
        foreach (var page in state.Pages)
        {
            _pages.Add(page);
        }

        var activePage = _pages.FirstOrDefault(p => p.Id == state.ActivePageId) ?? _pages[0];
        SwitchToPage(activePage, markManifestDirty: false);

        var totalStrokes = _pages.Sum(p => p.StrokeCount);
        SaveStatusText.Text = totalStrokes > 0
            ? $"Đã mở {_pages.Count} trang ({totalStrokes} nét)"
            : "Tự lưu bật";
    }

    private void SwitchToPage(NotebookPage targetPage, bool markManifestDirty = true)
    {
        if (ReferenceEquals(_currentPage, targetPage))
        {
            return;
        }

        _isSwitchingPage = true;
        try
        {
            if (_currentPage is not null)
            {
                _currentPage.Strokes.StrokesChanged -= Strokes_StrokesChanged;
            }

            _currentPage = targetPage;
            DrawingCanvas.Strokes = targetPage.Strokes;
            _currentPage.Strokes.StrokesChanged += Strokes_StrokesChanged;

            if (!ReferenceEquals(PageListBox.SelectedItem, targetPage))
            {
                PageListBox.SelectedItem = targetPage;
            }

            PageListBox.ScrollIntoView(targetPage);
        }
        finally
        {
            _isSwitchingPage = false;
        }

        if (markManifestDirty)
        {
            _manifestDirty = true;
            ScheduleAutoSave();
        }

        UpdateHistoryButtons();
        UpdatePageButtons();
        UpdateStatusBar();
    }

    private void ScheduleAutoSave()
    {
        if (SaveStatusText is not null)
        {
            SaveStatusText.Text = "Đang tự lưu...";
        }

        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void AutoSaveTimer_Tick(object? sender, EventArgs e)
    {
        _autoSaveTimer.Stop();
        FlushAutoSave();
    }

    private void FlushAutoSave()
    {
        if (_dirtyPageIds.Count == 0 && !_manifestDirty)
        {
            return;
        }

        try
        {
            foreach (var pageId in _dirtyPageIds.ToList())
            {
                var page = _pages.FirstOrDefault(p => p.Id == pageId);
                if (page is not null)
                {
                    NotebookStorage.SavePageStrokes(page);
                }
            }

            _dirtyPageIds.Clear();

            if (_manifestDirty && _currentPage is not null)
            {
                NotebookStorage.SaveManifest(_pages, _currentPage.Id);
                _manifestDirty = false;
            }

            if (SaveStatusText is not null)
            {
                SaveStatusText.Text = $"Đã tự lưu · {DateTime.Now:HH:mm:ss}";
            }
        }
        catch
        {
            if (SaveStatusText is not null)
            {
                SaveStatusText.Text = "Lỗi tự lưu";
            }
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _autoSaveTimer.Stop();
        FlushAutoSave();
    }

    private void Strokes_StrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
    {
        if (_currentPage is null)
        {
            return;
        }

        if (e.Added.Count > 0 || e.Removed.Count > 0)
        {
            if (!_isApplyingHistory && !_isSwitchingPage)
            {
                _currentPage.UndoStack.Push(
                    new StrokeChange(new StrokeCollection(e.Added), new StrokeCollection(e.Removed)));
                _currentPage.RedoStack.Clear();
                UpdateHistoryButtons();
            }

            _currentPage.RefreshStrokeCount();

            if (!_isSwitchingPage)
            {
                _dirtyPageIds.Add(_currentPage.Id);
                ScheduleAutoSave();
            }
        }

        UpdateStatusBar();
    }

    private void PageListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSwitchingPage || PageListBox.SelectedItem is not NotebookPage selectedPage)
        {
            return;
        }

        SwitchToPage(selectedPage);
    }

    private void PageListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        RenameCurrentPage();
    }

    private void AddPageButton_Click(object sender, RoutedEventArgs e) => CreateNewPage();

    private void CreateNewPage()
    {
        var nextNumber = _pages.Count + 1;
        var title = $"Trang {nextNumber}";
        while (_pages.Any(p => string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase)))
        {
            nextNumber++;
            title = $"Trang {nextNumber}";
        }

        var newPage = new NotebookPage(NotebookStorage.CreatePageId(), title);
        _pages.Add(newPage);
        _dirtyPageIds.Add(newPage.Id);
        _manifestDirty = true;

        SwitchToPage(newPage, markManifestDirty: true);
    }

    private void RenamePageButton_Click(object sender, RoutedEventArgs e) => RenameCurrentPage();

    private void RenameCurrentPage()
    {
        if (_currentPage is null)
        {
            return;
        }

        var dialog = new RenamePageDialog(_currentPage.Title)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.PageTitle))
        {
            _currentPage.Title = dialog.PageTitle;
            _manifestDirty = true;
            ScheduleAutoSave();
            UpdateStatusBar();
        }
    }

    private void DeletePageButton_Click(object sender, RoutedEventArgs e) => DeleteCurrentPage();

    private void DeleteCurrentPage()
    {
        if (_currentPage is null || _pages.Count <= 1)
        {
            return;
        }

        var confirm = MessageBox.Show(
            this,
            $"Xóa trang \"{_currentPage.Title}\" cùng toàn bộ {_currentPage.StrokeCount} nét vẽ?",
            "Xóa trang",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        var removedPage = _currentPage;
        var index = _pages.IndexOf(removedPage);

        removedPage.Strokes.StrokesChanged -= Strokes_StrokesChanged;
        _pages.Remove(removedPage);
        _dirtyPageIds.Remove(removedPage.Id);
        NotebookStorage.DeletePageFile(removedPage.Id);

        var nextIndex = Math.Min(index, _pages.Count - 1);
        _currentPage = null;
        _manifestDirty = true;
        SwitchToPage(_pages[nextIndex], markManifestDirty: true);
        FlushAutoSave();
    }

    private void NavigateRelativePage(int offset)
    {
        if (_currentPage is null || _pages.Count <= 1)
        {
            return;
        }

        var currentIndex = _pages.IndexOf(_currentPage);
        var nextIndex = currentIndex + offset;
        if (nextIndex >= 0 && nextIndex < _pages.Count)
        {
            SwitchToPage(_pages[nextIndex]);
        }
    }

    private void UpdateStylusDeviceStatus()
    {
        if (PressureStatusText is null)
        {
            return;
        }

        var hasStylus = Tablet.TabletDevices
            .Cast<TabletDevice>()
            .Any(device => device.Type == TabletDeviceType.Stylus);

        PressureStatusText.Text = hasStylus
            ? "Bút cảm ứng sẵn sàng (bật lực nhấn)"
            : "Chuột (chưa phát hiện bút cảm ứng)";
    }

    private void DrawingCanvas_StylusEvent(object sender, StylusEventArgs e)
    {
        if (PressureStatusText is null || e.StylusDevice is null)
        {
            return;
        }

        if (e.StylusDevice.TabletDevice?.Type != TabletDeviceType.Stylus)
        {
            return;
        }

        var points = e.GetStylusPoints(DrawingCanvas);
        if (points.Count == 0)
        {
            return;
        }

        var pressure = points[^1].PressureFactor;
        var modeLabel = e.Inverted ? "Đầu tẩy bút" : "Bút cảm ứng";
        PressureStatusText.Text = $"{modeLabel} · Lực nhấn: {Math.Round(pressure * 100):0}%";
    }

    private void DrawingCanvas_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
    {
        if (PressureStatusText is null || e.Stroke.StylusPoints.Count == 0)
        {
            return;
        }

        var minPressure = e.Stroke.StylusPoints.Min(p => p.PressureFactor);
        var maxPressure = e.Stroke.StylusPoints.Max(p => p.PressureFactor);

        if (Math.Abs(maxPressure - minPressure) > 0.01f)
        {
            PressureStatusText.Text =
                $"Lực nhấn nét vừa vẽ: {Math.Round(minPressure * 100):0}% – {Math.Round(maxPressure * 100):0}%";
        }
    }

    private void ApplyDrawingAttributes()
    {
        if (DrawingCanvas is null)
        {
            return;
        }

        if (_currentTool == ToolMode.StrokeEraser)
        {
            DrawingCanvas.EditingMode = InkCanvasEditingMode.EraseByStroke;
            UpdateStatusBar();
            return;
        }

        if (_currentTool == ToolMode.PointEraser)
        {
            DrawingCanvas.EraserShape = new EllipseStylusShape(_eraserSize, _eraserSize);
            DrawingCanvas.EditingMode = InkCanvasEditingMode.EraseByPoint;
            UpdateStatusBar();
            return;
        }

        DrawingCanvas.EditingMode = InkCanvasEditingMode.Ink;

        var isHighlighter = _currentTool == ToolMode.Highlighter;
        var size = isHighlighter ? _highlighterSize : _penSize;
        var color = isHighlighter ? _highlighterColor : _penColor;

        DrawingCanvas.DefaultDrawingAttributes = new DrawingAttributes
        {
            Color = color,
            Width = isHighlighter ? size * 0.6 : size,
            Height = size,
            FitToCurve = true,
            IgnorePressure = isHighlighter,
            IsHighlighter = isHighlighter,
            StylusTip = isHighlighter ? StylusTip.Rectangle : StylusTip.Ellipse
        };

        UpdateStatusBar();
    }

    private void SyncControlsToCurrentTool()
    {
        if (SizeSlider is null || SizeValueText is null || SizeLabelText is null)
        {
            return;
        }

        var size = _currentTool switch
        {
            ToolMode.Highlighter => _highlighterSize,
            ToolMode.PointEraser => _eraserSize,
            _ => _penSize
        };

        SizeLabelText.Text = _currentTool == ToolMode.PointEraser ? "Cỡ tẩy" : "Cỡ nét";
        SizeSlider.Value = size;
        SizeValueText.Text = $"{(int)size} px";

        if (_currentTool is ToolMode.Pen or ToolMode.Highlighter)
        {
            var activeColor = _currentTool == ToolMode.Highlighter ? _highlighterColor : _penColor;
            SelectColorSwatch(activeColor);
        }
    }

    private void SelectColorSwatch(Color color)
    {
        RadioButton[] swatches =
        [
            BlackColorButton,
            BlueColorButton,
            RedColorButton,
            GreenColorButton,
            YellowColorButton
        ];

        foreach (var swatch in swatches)
        {
            if (swatch?.Tag is string hex &&
                (Color)ColorConverter.ConvertFromString(hex) == color)
            {
                swatch.IsChecked = true;
                break;
            }
        }
    }

    private void PenToolButton_Checked(object sender, RoutedEventArgs e)
    {
        _currentTool = ToolMode.Pen;
        SyncControlsToCurrentTool();
        ApplyDrawingAttributes();
    }

    private void HighlighterToolButton_Checked(object sender, RoutedEventArgs e)
    {
        _currentTool = ToolMode.Highlighter;
        SyncControlsToCurrentTool();
        ApplyDrawingAttributes();
    }

    private void StrokeEraserToolButton_Checked(object sender, RoutedEventArgs e)
    {
        _currentTool = ToolMode.StrokeEraser;
        SyncControlsToCurrentTool();
        ApplyDrawingAttributes();
    }

    private void PointEraserToolButton_Checked(object sender, RoutedEventArgs e)
    {
        _currentTool = ToolMode.PointEraser;
        SyncControlsToCurrentTool();
        ApplyDrawingAttributes();
    }

    private void ColorSwatch_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string hex })
        {
            return;
        }

        var selectedColor = (Color)ColorConverter.ConvertFromString(hex);
        if (_currentTool == ToolMode.Highlighter)
        {
            _highlighterColor = selectedColor;
        }
        else
        {
            _penColor = selectedColor;
            if (_currentTool is ToolMode.StrokeEraser or ToolMode.PointEraser)
            {
                PenToolButton.IsChecked = true;
                return;
            }
        }

        ApplyDrawingAttributes();
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DrawingCanvas is null || SizeValueText is null)
        {
            return;
        }

        var size = Math.Round(e.NewValue);
        SizeValueText.Text = $"{(int)size} px";

        switch (_currentTool)
        {
            case ToolMode.Highlighter:
                _highlighterSize = size;
                break;
            case ToolMode.PointEraser:
                _eraserSize = size;
                break;
            default:
                _penSize = size;
                break;
        }

        if (_currentTool != ToolMode.StrokeEraser)
        {
            ApplyDrawingAttributes();
        }
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e) => Undo();

    private void RedoButton_Click(object sender, RoutedEventArgs e) => Redo();

    private void Undo()
    {
        if (_currentPage is null || _currentPage.UndoStack.Count == 0)
        {
            return;
        }

        var change = _currentPage.UndoStack.Pop();
        _isApplyingHistory = true;
        try
        {
            if (change.Added.Count > 0)
            {
                DrawingCanvas.Strokes.Remove(change.Added);
            }

            if (change.Removed.Count > 0)
            {
                DrawingCanvas.Strokes.Add(change.Removed);
            }
        }
        finally
        {
            _isApplyingHistory = false;
        }

        _currentPage.RedoStack.Push(change);
        UpdateHistoryButtons();
        UpdateStatusBar();
    }

    private void Redo()
    {
        if (_currentPage is null || _currentPage.RedoStack.Count == 0)
        {
            return;
        }

        var change = _currentPage.RedoStack.Pop();
        _isApplyingHistory = true;
        try
        {
            if (change.Removed.Count > 0)
            {
                DrawingCanvas.Strokes.Remove(change.Removed);
            }

            if (change.Added.Count > 0)
            {
                DrawingCanvas.Strokes.Add(change.Added);
            }
        }
        finally
        {
            _isApplyingHistory = false;
        }

        _currentPage.UndoStack.Push(change);
        UpdateHistoryButtons();
        UpdateStatusBar();
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (DrawingCanvas.Strokes.Count == 0)
        {
            return;
        }

        DrawingCanvas.Strokes.Clear();
    }

    private void ExportPngButton_Click(object sender, RoutedEventArgs e) => ExportPng();

    private void ExportPng()
    {
        if (_currentPage is null)
        {
            return;
        }

        var safeTitle = SanitizeFileName(_currentPage.Title);
        var dialog = new SaveFileDialog
        {
            Title = "Xuất trang hiện tại ra PNG",
            Filter = "PNG Image (*.png)|*.png",
            FileName = $"DcInk-{safeTitle}-{DateTime.Now:yyyyMMdd-HHmmss}.png"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var bitmap = PdfExporter.RenderPageToBitmap(_currentPage.Strokes, PageWidth, PageHeight, 192.0);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = File.Create(dialog.FileName);
        encoder.Save(stream);
        SaveStatusText.Text = "Đã xuất PNG";
    }

    private void ExportPdfButton_Click(object sender, RoutedEventArgs e) => ExportPdf();

    private void ExportPdf()
    {
        if (_pages.Count == 0)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Xuất sổ nhiều trang ra PDF",
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"DcInk-Notebook-{DateTime.Now:yyyyMMdd-HHmmss}.pdf"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            PdfExporter.ExportNotebook(_pages.ToList(), dialog.FileName, PageWidth, PageHeight);
            SaveStatusText.Text = $"Đã xuất PDF ({_pages.Count} trang)";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Không thể xuất PDF: {ex.Message}",
                "Lỗi xuất PDF",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrEmpty(cleaned) ? "Trang" : cleaned;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.Z:
                    Undo();
                    e.Handled = true;
                    return;
                case Key.Y:
                    Redo();
                    e.Handled = true;
                    return;
                case Key.S:
                    ExportPng();
                    e.Handled = true;
                    return;
                case Key.P:
                    ExportPdf();
                    e.Handled = true;
                    return;
                case Key.N:
                    CreateNewPage();
                    e.Handled = true;
                    return;
                case Key.PageUp:
                    NavigateRelativePage(-1);
                    e.Handled = true;
                    return;
                case Key.PageDown:
                    NavigateRelativePage(1);
                    e.Handled = true;
                    return;
            }
        }
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.Z)
        {
            Redo();
            e.Handled = true;
            return;
        }
        else if (Keyboard.Modifiers == ModifierKeys.None)
        {
            switch (e.Key)
            {
                case Key.B:
                    PenToolButton.IsChecked = true;
                    e.Handled = true;
                    return;
                case Key.M:
                    HighlighterToolButton.IsChecked = true;
                    e.Handled = true;
                    return;
                case Key.E:
                    StrokeEraserToolButton.IsChecked = true;
                    e.Handled = true;
                    return;
                case Key.D:
                    PointEraserToolButton.IsChecked = true;
                    e.Handled = true;
                    return;
                case Key.F2:
                    RenameCurrentPage();
                    e.Handled = true;
                    return;
            }
        }
    }

    private void UpdateHistoryButtons()
    {
        if (UndoButton is not null)
        {
            UndoButton.IsEnabled = _currentPage is { UndoStack.Count: > 0 };
        }

        if (RedoButton is not null)
        {
            RedoButton.IsEnabled = _currentPage is { RedoStack.Count: > 0 };
        }
    }

    private void UpdatePageButtons()
    {
        if (DeletePageButton is not null)
        {
            DeletePageButton.IsEnabled = _pages.Count > 1;
        }
    }

    private void UpdateStatusBar()
    {
        if (StatusToolText is not null)
        {
            var toolName = _currentTool switch
            {
                ToolMode.Pen => "Bút",
                ToolMode.Highlighter => "Đánh dấu",
                ToolMode.StrokeEraser => "Tẩy nét",
                ToolMode.PointEraser => "Tẩy điểm",
                _ => "Bút"
            };

            var pageInfo = _currentPage is not null
                ? $"Trang {_pages.IndexOf(_currentPage) + 1}/{_pages.Count}: {_currentPage.Title}"
                : "Trang 1/1";

            StatusToolText.Text = $"{pageInfo} · {PageWidth} × {PageHeight} · {toolName}";
        }

        if (StrokeCountText is not null && DrawingCanvas is not null)
        {
            StrokeCountText.Text = $"{DrawingCanvas.Strokes.Count} nét";
        }
    }
}
