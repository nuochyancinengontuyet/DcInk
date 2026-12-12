using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DcInk;

public partial class MainWindow : Window
{
    private const int PageWidth = 1200;
    private const int PageHeight = 840;
    private const double MinZoom = 0.25;
    private const double MaxZoom = 2.50;

    private enum ToolMode
    {
        Pen,
        Highlighter,
        StrokeEraser,
        PointEraser,
        Select,
        Pan,
        Shape
    }

    private readonly ObservableCollection<NotebookPage> _pages = [];
    private readonly HashSet<string> _dirtyPageIds = [];
    private readonly HashSet<string> _dirtyThumbnailPageIds = [];
    private readonly List<string> _pendingLoadErrors = [];
    private readonly DispatcherTimer _autoSaveTimer;

    private static Brush GetThemeBrush(string key, Brush fallback) =>
        Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private const string SaveOkBrush = "SaveOkBrush";
    private const string SaveWarnBrush = "SaveWarnBrush";
    private const string SaveErrorBrush = "SaveErrorBrush";
    private static Brush ActiveButtonBrush => GetThemeBrush("AccentSoftBrush", Brushes.LightSteelBlue);

    private NotebookPage? _currentPage;
    private PageLayer? _attachedLayer;
    private ToolMode _currentTool = ToolMode.Pen;
    private Color _penColor = (Color)ColorConverter.ConvertFromString("#1F242D");
    private Color _highlighterColor = (Color)ColorConverter.ConvertFromString("#FACC15");
    private double _penSize = 3;
    private double _highlighterSize = 18;
    private double _eraserSize = 16;
    private double _zoomFactor = 1.0;
    private bool _isFitToPage = true;
    private bool _isUpdatingZoomControl;
    private bool _isUpdatingPaperControl;
    private bool _isUpdatingLayerOpacity;
    private bool _isSwitchingLayer;
    private bool _isApplyingHistory;
    private bool _isSwitchingPage;
    private bool _manifestDirty;
    private StrokeTransformChange? _pendingTransformChange;
    private ShapeKind _currentShapeKind = ShapeKind.Rectangle;
    private bool _isDrawingShape;
    private Point _shapeStartPoint;

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        LoadWorkspacePreferences();

        _autoSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        _autoSaveTimer.Tick += AutoSaveTimer_Tick;

        _pages.CollectionChanged += Pages_CollectionChanged;
        PageListBox.ItemsSource = _pages;
        (_continuous ? ContinuousMode : SingleMode).IsChecked = true;
        UpdateModeControls(animate: false);

        LoadNotebook();
        SyncControlsToCurrentTool();
        ApplyDrawingAttributes();
        UpdateStylusDeviceStatus();
        UpdateStatusBar();

        SourceInitialized += MainWindow_SourceInitialized;
        Loaded += MainWindow_Loaded;
        SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        ThemeManager.ApplyTheme(ThemeManager.CurrentPreference, this);
    }

    private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General ||
            ThemeManager.CurrentPreference != AppThemePreference.System)
        {
            return;
        }

        Dispatcher.Invoke(() =>
        {
            ThemeManager.ApplyTheme(AppThemePreference.System, this);
            UpdateShapeButtonAppearance();
            SetZoom(_zoomFactor, _isFitToPage);
        });
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        StopScrolling();
        SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        SaveWorkspacePreferences();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (RootChromeGrid is not null)
        {
            RootChromeGrid.Margin = WindowState == WindowState.Maximized
                ? new Thickness(7)
                : new Thickness(0);
        }

        if (MaximizeRestoreButton is not null)
        {
            MaximizeRestoreButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeRestoreButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ThemeMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } &&
            Enum.TryParse<AppThemePreference>(tag, ignoreCase: true, out var preference))
        {
            ThemeManager.ApplyTheme(preference, this);
            UpdateShapeButtonAppearance();
            SetZoom(_zoomFactor, _isFitToPage);
        }
    }

    private void PrevPageButton_Click(object sender, RoutedEventArgs e) => NavigateRelativePage(-1);

    private void NextPageButton_Click(object sender, RoutedEventArgs e) => NavigateRelativePage(1);

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyFitToPage();
        RevealCurrentPage(animate: false);
        UpdateToolIndicator(animate: false);

        if (_pendingLoadErrors.Count == 0)
        {
            return;
        }

        var details = string.Join("\n• ", _pendingLoadErrors);
        _pendingLoadErrors.Clear();

        MessageBox.Show(
            this,
            $"Một số dữ liệu nét vẽ không đọc được và không được xem là trang trống:\n\n• {details}\n\nFile gốc trên đĩa vẫn được giữ nguyên cho đến khi bạn vẽ mới lên trang đó.",
            "Cảnh báo đọc dữ liệu",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void LoadNotebook()
    {
        var state = NotebookStorage.Load();
        _pages.Clear();
        foreach (var page in state.Pages)
        {
            RefreshPageThumbnail(page);
            _pages.Add(page);
        }

        var activePage = _pages.FirstOrDefault(p => p.Id == state.ActivePageId) ?? _pages[0];
        SwitchToPage(activePage, markManifestDirty: false);

        if (state.LoadErrors.Count > 0)
        {
            _pendingLoadErrors.AddRange(state.LoadErrors);
            SetSaveStatus($"Lỗi đọc {state.LoadErrors.Count} mục", SaveErrorBrush);
            return;
        }

        var totalStrokes = _pages.Sum(p => p.StrokeCount);
        SetSaveStatus(
            totalStrokes > 0 ? $"Đã mở {_pages.Count} trang ({totalStrokes} nét)" : "Tự lưu bật",
            SaveOkBrush);
    }

    private void SetSaveStatus(string text, string brushKey)
    {
        if (SaveStatusText is not null)
        {
            SaveStatusText.Text = text;
            SaveStatusText.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        }
    }

    private void SwitchToPage(NotebookPage targetPage, bool markManifestDirty = true, bool reveal = true)
    {
        if (ReferenceEquals(_currentPage, targetPage))
        {
            if (reveal) RevealCurrentPage();
            return;
        }

        CancelShapePreview();
        _pendingTransformChange = null;
        _isSwitchingPage = true;
        try
        {
            if (_currentPage is not null)
            {
                ClearInkSelection();
                DetachActiveLayer();
                if (_dirtyThumbnailPageIds.Contains(_currentPage.Id))
                {
                    RefreshPageThumbnail(_currentPage);
                }
            }

            _currentPage = targetPage;
            _activeSurface = GetSurface(targetPage);
            PageHeading.DataContext = targetPage;
            LayerListBox.ItemsSource = _currentPage.Layers;
            AttachActiveLayer(_currentPage.ActiveLayer);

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

        ApplyCurrentPagePaper();
        if (reveal) RevealCurrentPage();
        UpdateHistoryButtons();
        UpdateStatusBar();
    }

    private void ApplyCurrentPagePaper()
    {
        if (_currentPage is null)
        {
            return;
        }

        _isUpdatingPaperControl = true;
        try
        {
            foreach (var choice in PaperChoices.Children.OfType<RadioButton>())
            {
                choice.IsChecked = choice.Tag as string == _currentPage.PaperStyle.ToString();
            }
        }
        finally
        {
            _isUpdatingPaperControl = false;
        }
    }

    private void PaperChoice_Checked(object sender, RoutedEventArgs e)
    {
        if (!_isUpdatingPaperControl && sender is RadioButton { Tag: string tag } &&
            Enum.TryParse<PaperStyle>(tag, out var style))
        {
            SetCurrentPagePaperStyle(style);
        }
    }

    private void OverflowPaperStyle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } &&
            Enum.TryParse<PaperStyle>(tag, ignoreCase: true, out var style))
        {
            SetCurrentPagePaperStyle(style);
        }
    }

    private void SetCurrentPagePaperStyle(PaperStyle style)
    {
        if (_currentPage is null || _currentPage.PaperStyle == style)
        {
            return;
        }

        _currentPage.PaperStyle = style;
        _activeSurface.Paper.Background = PaperRenderer.CreatePaperBrush(PageWidth, PageHeight, style);
        ApplyCurrentPagePaper();
        RefreshPageThumbnail(_currentPage);
        _manifestDirty = true;
        ScheduleAutoSave();
        UpdateStatusBar();
    }

    private void RefreshPageThumbnail(NotebookPage page)
    {
        foreach (var layer in page.Layers)
        {
            layer.Thumbnail = PdfExporter.RenderLayerThumbnail(layer.Strokes, PageWidth, PageHeight);
        }

        page.Thumbnail = PdfExporter.RenderThumbnail(page, PageWidth, PageHeight);
        _dirtyThumbnailPageIds.Remove(page.Id);
    }

    private void DetachActiveLayer()
    {
        if (_attachedLayer is not null)
        {
            _attachedLayer.Strokes.StrokesChanged -= Strokes_StrokesChanged;
            _attachedLayer = null;
        }
    }

    private void AttachActiveLayer(PageLayer layer)
    {
        CancelShapePreview();
        _isSwitchingLayer = true;
        try
        {
            DetachActiveLayer();
            if (_currentPage is not null)
            {
                _currentPage.ActiveLayer = layer;
            }

            _attachedLayer = layer;
            ClearInkSelection();
            layer.Strokes.StrokesChanged += Strokes_StrokesChanged;

            if (LayerListBox is not null && !ReferenceEquals(LayerListBox.SelectedItem, layer))
            {
                LayerListBox.SelectedItem = layer;
            }

            SyncLayerOpacityControl(layer);
            RebuildLayerVisuals();
            UpdateLayerButtons();
        }
        finally
        {
            _isSwitchingLayer = false;
        }
    }

    private void SyncLayerOpacityControl(PageLayer layer)
    {
        if (LayerOpacitySlider is null || LayerOpacityValueText is null)
        {
            return;
        }

        var pct = Math.Round(layer.Opacity * 100);
        _isUpdatingLayerOpacity = true;
        try
        {
            LayerOpacitySlider.Value = Math.Clamp(pct, LayerOpacitySlider.Minimum, LayerOpacitySlider.Maximum);
        }
        finally
        {
            _isUpdatingLayerOpacity = false;
        }

        LayerOpacityValueText.Text = $"{pct:0}%";
    }

    private void RebuildLayerVisuals() => _activeSurface.SyncLayers();

    private void UpdateLayerButtons()
    {
        if (_currentPage is null || MoveLayerUpButton is null)
        {
            return;
        }

        var idx = _currentPage.Layers.IndexOf(_currentPage.ActiveLayer);
        var count = _currentPage.Layers.Count;
        MoveLayerUpButton.IsEnabled = idx > 0;
        MoveLayerDownButton.IsEnabled = idx >= 0 && idx < count - 1;
        MergeDownLayerButton.IsEnabled = idx >= 0 && idx < count - 1;
        DeleteLayerButton.IsEnabled = count > 1;
    }

    private void LayerPanelToggleButton_Changed(object sender, RoutedEventArgs e)
    {
        if (LayerSidebarBorder is null || LayerPanelToggleButton is null)
        {
            return;
        }

        if (!_updatingFocus) FocusButton.IsChecked = false;
        AnimatePanel(LayerSidebarBorder, LayerPanelToggleButton.IsChecked == true);
    }

    private void LayerListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSwitchingLayer || _isSwitchingPage || LayerListBox.SelectedItem is not PageLayer selectedLayer)
        {
            return;
        }

        AttachActiveLayer(selectedLayer);
        _manifestDirty = true;
        ScheduleAutoSave();
        UpdateStatusBar();
    }

    private void LayerListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindVisualParent<Button>(source) is not null)
        {
            return;
        }

        if (_currentPage is not null)
        {
            RenameLayer(_currentPage.ActiveLayer);
        }
    }

    private void AddLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is null)
        {
            return;
        }

        var nextNum = _currentPage.Layers.Count + 1;
        var name = $"Lớp {nextNum}";
        while (_currentPage.Layers.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            nextNum++;
            name = $"Lớp {nextNum}";
        }

        var newLayer = new PageLayer(NotebookStorage.CreateId(), name);
        newLayer.Thumbnail = PdfExporter.RenderLayerThumbnail(newLayer.Strokes, PageWidth, PageHeight);

        var insertIndex = Math.Max(0, _currentPage.Layers.IndexOf(_currentPage.ActiveLayer));
        _currentPage.Layers.Insert(insertIndex, newLayer);
        AttachActiveLayer(newLayer);

        _dirtyPageIds.Add(_currentPage.Id);
        _dirtyThumbnailPageIds.Add(_currentPage.Id);
        _manifestDirty = true;
        ScheduleAutoSave();
        UpdateStatusBar();
    }

    private void MoveLayerUpButton_Click(object sender, RoutedEventArgs e) => MoveActiveLayer(-1);

    private void MoveLayerDownButton_Click(object sender, RoutedEventArgs e) => MoveActiveLayer(1);

    private void MoveActiveLayer(int offset)
    {
        if (_currentPage is null)
        {
            return;
        }

        var active = _currentPage.ActiveLayer;
        var idx = _currentPage.Layers.IndexOf(active);
        var targetIdx = idx + offset;
        if (idx < 0 || targetIdx < 0 || targetIdx >= _currentPage.Layers.Count)
        {
            return;
        }

        _isSwitchingLayer = true;
        try
        {
            _currentPage.Layers.Move(idx, targetIdx);
            LayerListBox.SelectedItem = active;
        }
        finally
        {
            _isSwitchingLayer = false;
        }

        RebuildLayerVisuals();
        UpdateLayerButtons();
        RefreshPageThumbnail(_currentPage);
        _manifestDirty = true;
        ScheduleAutoSave();
    }

    private void DuplicateLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is not null)
        {
            DuplicateLayer(_currentPage.ActiveLayer);
        }
    }

    private void DuplicateLayer(PageLayer source)
    {
        if (_currentPage is null)
        {
            return;
        }

        var idx = _currentPage.Layers.IndexOf(source);
        if (idx < 0)
        {
            return;
        }

        var copy = new PageLayer(
            NotebookStorage.CreateId(),
            $"{source.Name} (bản sao)",
            source.Strokes.Clone(),
            source.IsVisible,
            isLocked: false,
            opacity: source.Opacity);
        copy.Thumbnail = PdfExporter.RenderLayerThumbnail(copy.Strokes, PageWidth, PageHeight);

        _currentPage.Layers.Insert(idx, copy);
        AttachActiveLayer(copy);
        _currentPage.RefreshStrokeCount();
        RefreshPageThumbnail(_currentPage);

        _dirtyPageIds.Add(_currentPage.Id);
        _manifestDirty = true;
        ScheduleAutoSave();
        UpdateStatusBar();
    }

    private void MergeDownLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is not null)
        {
            MergeLayerDown(_currentPage.ActiveLayer);
        }
    }

    private void MergeLayerDown(PageLayer upperLayer)
    {
        if (_currentPage is null)
        {
            return;
        }

        var idx = _currentPage.Layers.IndexOf(upperLayer);
        if (idx < 0 || idx >= _currentPage.Layers.Count - 1)
        {
            return;
        }

        var lowerLayer = _currentPage.Layers[idx + 1];
        if (lowerLayer.HasLoadError || upperLayer.HasLoadError)
        {
            MessageBox.Show(this, "Không thể gộp lớp có nét vẽ không đọc được.", "Gộp lớp",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (lowerLayer.IsLocked)
        {
            MessageBox.Show(
                this,
                $"Lớp bên dưới (\"{lowerLayer.Name}\") đang bị khóa. Hãy mở khóa trước khi gộp.",
                "Không thể gộp lớp",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (!FlushBeforeRemoval()) return;
        var clonedStrokes = upperLayer.Strokes.Clone();
        lowerLayer.Strokes.Add(clonedStrokes);
        lowerLayer.RefreshStrokeCount();

        var remainingLayers = _currentPage.Layers.Where(l => !ReferenceEquals(l, upperLayer)).ToList();
        var wasActive = ReferenceEquals(_currentPage.ActiveLayer, upperLayer);

        // Save lower layer strokes and updated manifest before removing upper layer file
        _autoSaveTimer.Stop();
        try
        {
            NotebookStorage.SaveLayerStrokes(_currentPage.Id, lowerLayer);
            var tempPage = new NotebookPage(_currentPage.Id, _currentPage.Title, paperStyle: _currentPage.PaperStyle, layers: remainingLayers, activeLayerId: lowerLayer.Id)
            {
                IsFavorite = _currentPage.IsFavorite
            };
            var manifestPages = _pages.Select(p => ReferenceEquals(p, _currentPage) ? tempPage : p).ToList();
            NotebookStorage.SaveManifest(manifestPages, _currentPage.Id);
        }
        catch (Exception ex)
        {
            lowerLayer.Strokes.Remove(clonedStrokes);
            lowerLayer.RefreshStrokeCount();
            MessageBox.Show(this, $"Không thể gộp lớp: {ex.Message}", "Lỗi gộp lớp", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (wasActive)
        {
            DetachActiveLayer();
        }

        _currentPage.Layers.Remove(upperLayer);
        AttachActiveLayer(lowerLayer);
        _currentPage.RefreshStrokeCount();
        RefreshPageThumbnail(_currentPage);
        NotebookStorage.DeleteLayerFile(_currentPage.Id, upperLayer.Id);
        SetSaveStatus($"Đã gộp lớp · {DateTime.Now:HH:mm:ss}", SaveOkBrush);
        UpdateStatusBar();
    }

    private void DeleteLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is not null)
        {
            DeleteLayer(_currentPage.ActiveLayer);
        }
    }

    private void DeleteLayer(PageLayer targetLayer)
    {
        if (_currentPage is null || _currentPage.Layers.Count <= 1)
        {
            return;
        }

        var confirm = MessageBox.Show(
            this,
            $"Xóa \"{targetLayer.Name}\" cùng {targetLayer.StrokeCount} nét vẽ?",
            "Xóa lớp",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        var idx = _currentPage.Layers.IndexOf(targetLayer);
        if (idx < 0)
        {
            return;
        }

        if (!FlushBeforeRemoval()) return;
        var remainingLayers = _currentPage.Layers.Where(l => !ReferenceEquals(l, targetLayer)).ToList();
        var nextActive = ReferenceEquals(_currentPage.ActiveLayer, targetLayer)
            ? remainingLayers[Math.Min(idx, remainingLayers.Count - 1)]
            : _currentPage.ActiveLayer;

        _autoSaveTimer.Stop();
        try
        {
            var tempPage = new NotebookPage(_currentPage.Id, _currentPage.Title, paperStyle: _currentPage.PaperStyle, layers: remainingLayers, activeLayerId: nextActive.Id)
            {
                IsFavorite = _currentPage.IsFavorite
            };
            var manifestPages = _pages.Select(p => ReferenceEquals(p, _currentPage) ? tempPage : p).ToList();
            NotebookStorage.SaveManifest(manifestPages, _currentPage.Id);
        }
        catch (Exception ex)
        {
            SetSaveStatus("Lỗi lưu danh sách lớp", SaveErrorBrush);
            MessageBox.Show(this, $"Không thể xóa lớp: {ex.Message}", "Lỗi xóa lớp", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (ReferenceEquals(_attachedLayer, targetLayer))
        {
            DetachActiveLayer();
        }

        _currentPage.Layers.Remove(targetLayer);
        AttachActiveLayer(nextActive);
        _currentPage.RefreshStrokeCount();
        RefreshPageThumbnail(_currentPage);
        NotebookStorage.DeleteLayerFile(_currentPage.Id, targetLayer.Id);
        SetSaveStatus($"Đã xóa lớp · {DateTime.Now:HH:mm:ss}", SaveOkBrush);
        UpdateStatusBar();
    }

    private void RenameLayer(PageLayer targetLayer)
    {
        var dialog = new RenamePageDialog(targetLayer.Name)
        {
            Owner = this,
            Title = "Đổi tên lớp"
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.PageTitle))
        {
            targetLayer.Name = dialog.PageTitle;
            _manifestDirty = true;
            ScheduleAutoSave();
            UpdateStatusBar();
        }
    }

    private void LayerVisibilityButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: PageLayer layer } || _currentPage is null)
        {
            return;
        }

        layer.IsVisible = !layer.IsVisible;
        UpdateStatusBar();
        RebuildLayerVisuals();
        RefreshPageThumbnail(_currentPage);
        _manifestDirty = true;
        ScheduleAutoSave();
        e.Handled = true;
    }

    private void LayerLockButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: PageLayer layer } || _currentPage is null)
        {
            return;
        }

        layer.IsLocked = !layer.IsLocked;
        RebuildLayerVisuals();
        _manifestDirty = true;
        ScheduleAutoSave();
        UpdateStatusBar();
        e.Handled = true;
    }

    private void LayerOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUpdatingLayerOpacity || _currentPage is null || LayerOpacityValueText is null)
        {
            return;
        }

        var pct = Math.Round(e.NewValue);
        LayerOpacityValueText.Text = $"{pct:0}%";
        _currentPage.ActiveLayer.Opacity = pct / 100.0;
        if (_currentPage.ActiveLayer.IsVisible)
        {
            DrawingCanvas.Opacity = _currentPage.ActiveLayer.Opacity;
        }

        _dirtyThumbnailPageIds.Add(_currentPage.Id);
        _manifestDirty = true;
        ScheduleAutoSave();
    }

    private void LayerItem_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement { ContextMenu: { } menu, DataContext: PageLayer layer } || _currentPage is null)
        {
            return;
        }

        menu.DataContext = layer;
        var idx = _currentPage.Layers.IndexOf(layer);
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            if (string.Equals(item.Header as string, "Xóa lớp", StringComparison.Ordinal))
            {
                item.IsEnabled = _currentPage.Layers.Count > 1;
            }
            else if (string.Equals(item.Header as string, "Gộp xuống dưới", StringComparison.Ordinal))
            {
                item.IsEnabled = idx >= 0 && idx < _currentPage.Layers.Count - 1;
            }
        }
    }

    private static PageLayer? GetMenuTargetLayer(object sender)
    {
        if (sender is MenuItem menuItem)
        {
            if (menuItem.DataContext is PageLayer layer)
            {
                return layer;
            }

            if (menuItem.Parent is ContextMenu { DataContext: PageLayer parentLayer })
            {
                return parentLayer;
            }
        }

        return null;
    }

    private void LayerMenuRename_Click(object sender, RoutedEventArgs e)
    {
        if (GetMenuTargetLayer(sender) is { } layer)
        {
            RenameLayer(layer);
        }
    }

    private void LayerMenuDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (GetMenuTargetLayer(sender) is { } layer)
        {
            DuplicateLayer(layer);
        }
    }

    private void LayerMenuMergeDown_Click(object sender, RoutedEventArgs e)
    {
        if (GetMenuTargetLayer(sender) is { } layer)
        {
            MergeLayerDown(layer);
        }
    }

    private void LayerMenuDelete_Click(object sender, RoutedEventArgs e)
    {
        if (GetMenuTargetLayer(sender) is { } layer)
        {
            DeleteLayer(layer);
        }
    }

    private void RefreshDirtyThumbnails()
    {
        if (_dirtyThumbnailPageIds.Count == 0)
        {
            return;
        }

        foreach (var pageId in _dirtyThumbnailPageIds.ToList())
        {
            var page = _pages.FirstOrDefault(p => p.Id == pageId);
            if (page is not null)
            {
                RefreshPageThumbnail(page);
            }
            else
            {
                _dirtyThumbnailPageIds.Remove(pageId);
            }
        }
    }

    private void ScheduleAutoSave()
    {
        SetSaveStatus("Đang tự lưu...", SaveWarnBrush);

        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void AutoSaveTimer_Tick(object? sender, EventArgs e)
    {
        _autoSaveTimer.Stop();
        RefreshDirtyThumbnails();
        TryFlushAutoSave(out _);
    }

    private bool TryFlushAutoSave(out string? errorMessage)
    {
        errorMessage = null;
        if (_dirtyPageIds.Count == 0 && !_manifestDirty)
        {
            return true;
        }

        try
        {
            foreach (var pageId in _dirtyPageIds.ToList())
            {
                var page = _pages.FirstOrDefault(p => p.Id == pageId);
                if (page is not null)
                {
                    _manifestDirty |= page.NeedsLayerMigration;
                    NotebookStorage.SavePageStrokes(page);
                }

                _dirtyPageIds.Remove(pageId);
            }

            if (!_manifestDirty && !NotebookStorage.ManifestExists())
            {
                _manifestDirty = true;
            }

            if (_manifestDirty && _currentPage is not null)
            {
                NotebookStorage.SaveManifest(_pages, _currentPage.Id);
                _manifestDirty = false;
            }

            SetSaveStatus($"Đã tự lưu · {DateTime.Now:HH:mm:ss}", SaveOkBrush);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            SetSaveStatus("Lỗi tự lưu · bấm để thử lại", SaveErrorBrush);
            return false;
        }
    }

    private bool FlushBeforeRemoval()
    {
        // Persist pending edits on other pages before switching to a reduced manifest.
        _autoSaveTimer.Stop();
        RefreshDirtyThumbnails();
        if (TryFlushAutoSave(out var error)) return true;
        MessageBox.Show(this, $"Chưa thể lưu thay đổi, thao tác đã dừng.\n{error}",
            "Lỗi lưu sổ", MessageBoxButton.OK, MessageBoxImage.Error);
        return false;
    }

    private void SaveNowMenu_Click(object sender, RoutedEventArgs e)
    {
        SaveNotebookNow();
    }

    private void SaveNotebookNow()
    {
        _autoSaveTimer.Stop();
        RefreshDirtyThumbnails();

        if (_dirtyPageIds.Count == 0 && !_manifestDirty && NotebookStorage.ManifestExists())
        {
            SetSaveStatus($"Đã lưu · {DateTime.Now:HH:mm:ss}", SaveOkBrush);
            return;
        }

        if (TryFlushAutoSave(out var error))
        {
            SetSaveStatus($"Đã lưu · {DateTime.Now:HH:mm:ss}", SaveOkBrush);
        }
        else
        {
            MessageBox.Show(
                this,
                $"Không thể lưu dữ liệu sổ: {error}",
                "Lỗi lưu sổ",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _autoSaveTimer.Stop();

        while (_dirtyPageIds.Count > 0 || _manifestDirty)
        {
            if (TryFlushAutoSave(out var error))
            {
                break;
            }

            var choice = MessageBox.Show(
                this,
                $"Không thể tự lưu dữ liệu trước khi đóng ứng dụng:\n{error}\n\n• Chọn 'Yes' để thử lưu lại ngay.\n• Chọn 'Cancel' để ở lại ứng dụng.\n• Chọn 'No' để thoát và bỏ các thay đổi chưa lưu.",
                "Tự lưu thất bại",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Warning,
                MessageBoxResult.Cancel);

            if (choice == MessageBoxResult.Yes)
            {
                continue;
            }

            if (choice == MessageBoxResult.Cancel)
            {
                e.Cancel = true;
                return;
            }

            break;
        }
    }

    private void Strokes_StrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
    {
        if (_currentPage is null)
        {
            return;
        }

        if (e.Added.Count > 0 || e.Removed.Count > 0)
        {
            if (!_isApplyingHistory && !_isSwitchingPage && !_isSwitchingLayer)
            {
                _currentPage.UndoStack.Push(
                    new StrokeChange(_currentPage.ActiveLayer, new StrokeCollection(e.Added), new StrokeCollection(e.Removed)));
                _currentPage.RedoStack.Clear();
                UpdateHistoryButtons();
            }

            _currentPage.RefreshStrokeCount();

            if (!_isSwitchingPage && !_isSwitchingLayer)
            {
                _dirtyPageIds.Add(_currentPage.Id);
                _dirtyThumbnailPageIds.Add(_currentPage.Id);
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
        if (e.OriginalSource is DependencyObject source && FindVisualParent<Button>(source) is not null)
        {
            return;
        }

        if (_currentPage is not null)
        {
            RenamePage(_currentPage);
        }
    }

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        var current = VisualTreeHelper.GetParent(child);
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private void PageMenuButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button)
        {
            return;
        }

        PreparePageContextMenu(menu, button.DataContext as NotebookPage);
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void PageItem_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } element)
        {
            PreparePageContextMenu(menu, element.DataContext as NotebookPage);
        }
    }

    private void PreparePageContextMenu(ContextMenu menu, NotebookPage? page)
    {
        menu.DataContext = page;
        PreparePageActions(menu, page);
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            if (string.Equals(item.Header as string, "Xóa trang", StringComparison.Ordinal))
            {
                item.IsEnabled = _pages.Count > 1;
            }
        }
    }

    private void PageMenuRename_Click(object sender, RoutedEventArgs e)
    {
        if (GetMenuTargetPage(sender) is { } page)
        {
            RenamePage(page);
        }
    }

    private void PageMenuDelete_Click(object sender, RoutedEventArgs e)
    {
        if (GetMenuTargetPage(sender) is { } page)
        {
            DeletePage(page);
        }
    }

    private static NotebookPage? GetMenuTargetPage(object sender)
    {
        if (sender is Button { DataContext: NotebookPage headingPage })
        {
            return headingPage;
        }

        if (sender is MenuItem menuItem)
        {
            if (menuItem.DataContext is NotebookPage page)
            {
                return page;
            }

            if (menuItem.Parent is ContextMenu { DataContext: NotebookPage parentPage })
            {
                return parentPage;
            }
        }

        return null;
    }

    private void AddPageButton_Click(object sender, RoutedEventArgs e) => CreateNewPage();

    private void CreateNewPage(bool atEnd = false)
    {
        var nextNumber = _pages.Count + 1;
        var title = $"Trang {nextNumber}";
        while (_pages.Any(p => string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase)))
        {
            nextNumber++;
            title = $"Trang {nextNumber}";
        }

        var inheritedPaper = (atEnd ? _pages.LastOrDefault() : _currentPage)?.PaperStyle ?? PaperStyle.Plain;
        var newPage = new NotebookPage(NotebookStorage.CreatePageId(), title, paperStyle: inheritedPaper);
        RefreshPageThumbnail(newPage);
        _pages.Add(newPage);
        _dirtyPageIds.Add(newPage.Id);
        _manifestDirty = true;

        SwitchToPage(newPage, markManifestDirty: true);
    }

    private void RenamePage(NotebookPage targetPage)
    {
        var dialog = new RenamePageDialog(targetPage.Title)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.PageTitle))
        {
            targetPage.Title = dialog.PageTitle;
            _manifestDirty = true;
            ScheduleAutoSave();
            UpdateStatusBar();
        }
    }

    private void DeletePage(NotebookPage targetPage)
    {
        if (_pages.Count <= 1)
        {
            return;
        }

        var confirm = MessageBox.Show(
            this,
            $"Xóa trang \"{targetPage.Title}\" cùng toàn bộ {targetPage.StrokeCount} nét vẽ khỏi sổ?",
            "Xóa trang",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        var index = _pages.IndexOf(targetPage);
        if (index < 0)
        {
            return;
        }

        if (!FlushBeforeRemoval()) return;
        var remainingPages = _pages.Where(p => !ReferenceEquals(p, targetPage)).ToList();
        var isDeletingCurrent = ReferenceEquals(_currentPage, targetPage);
        var nextActivePage = isDeletingCurrent
            ? remainingPages[Math.Min(index, remainingPages.Count - 1)]
            : _currentPage ?? remainingPages[0];

        // Save updated page manifest BEFORE deleting the old stroke file.
        _autoSaveTimer.Stop();
        try
        {
            NotebookStorage.SaveManifest(remainingPages, nextActivePage.Id);
        }
        catch (Exception ex)
        {
            SetSaveStatus("Lỗi lưu danh sách trang", SaveErrorBrush);
            MessageBox.Show(
                this,
                $"Không thể lưu danh sách trang mới nên chưa xóa trang \"{targetPage.Title}\":\n{ex.Message}",
                "Lỗi xóa trang",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (isDeletingCurrent)
        {
            DetachActiveLayer();
        }

        _pages.Remove(targetPage);
        _dirtyPageIds.Remove(targetPage.Id);
        _dirtyThumbnailPageIds.Remove(targetPage.Id);
        _manifestDirty = false;

        if (isDeletingCurrent)
        {
            _currentPage = null;
            SwitchToPage(nextActivePage, markManifestDirty: false);
        }
        else
        {
            RevealCurrentPage(animate: false);
            UpdateStatusBar();
        }

        NotebookStorage.DeletePageFiles(targetPage);
        SetSaveStatus($"Đã xóa trang · {DateTime.Now:HH:mm:ss}", SaveOkBrush);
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
            ? "Bút cảm ứng"
            : "Chuột";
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
        if (_currentPage is null) return;

        UpdateShapeButtonAppearance();
        CurrentInk.Fill = new SolidColorBrush(_currentTool == ToolMode.Highlighter ? _highlighterColor : _penColor);
        SizePanel.IsEnabled = _currentTool is ToolMode.Pen or ToolMode.Highlighter or ToolMode.Shape or ToolMode.PointEraser;
        SizePanel.Opacity = SizePanel.IsEnabled ? 1 : 0.45;
        if (_currentTool != ToolMode.Shape && _isDrawingShape) CancelShapePreview();
        foreach (var sheet in _surfaces.Values) ConfigureEditor(sheet.Ink);
        UpdateStatusBar();
    }

    private void ConfigureEditor(InkCanvas canvas)
    {
        if (_currentTool != ToolMode.Select && canvas.GetSelectedStrokes().Count > 0)
            canvas.Select(new StrokeCollection());
        canvas.UseCustomCursor = _currentTool is ToolMode.Pan or ToolMode.Shape;
        canvas.Cursor = _currentTool switch
        {
            ToolMode.Pan => Cursors.Hand,
            ToolMode.Shape => Cursors.Cross,
            _ => Cursors.Arrow
        };
        canvas.EditingMode = _currentTool switch
        {
            ToolMode.Pan or ToolMode.Shape => InkCanvasEditingMode.None,
            ToolMode.Select => InkCanvasEditingMode.Select,
            ToolMode.StrokeEraser => InkCanvasEditingMode.EraseByStroke,
            ToolMode.PointEraser => InkCanvasEditingMode.EraseByPoint,
            _ => InkCanvasEditingMode.Ink
        };
        if (_currentTool == ToolMode.PointEraser)
        {
            canvas.EraserShape = new EllipseStylusShape(_eraserSize, _eraserSize);
        }
        if (canvas.EditingMode != InkCanvasEditingMode.Ink) return;

        var isHighlighter = _currentTool == ToolMode.Highlighter;
        var size = isHighlighter ? _highlighterSize : _penSize;
        var color = isHighlighter ? _highlighterColor : _penColor;

        canvas.DefaultDrawingAttributes = new DrawingAttributes
        {
            Color = color,
            Width = isHighlighter ? size * 0.6 : size,
            Height = size,
            FitToCurve = true,
            IgnorePressure = isHighlighter,
            IsHighlighter = isHighlighter,
            StylusTip = isHighlighter ? StylusTip.Rectangle : StylusTip.Ellipse
        };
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

        SizeLabelText.Text = _currentTool == ToolMode.PointEraser ? "Cỡ tẩy" : "Cỡ";
        SizeSlider.Value = size;
        SizeValueText.Text = $"{(int)size} px";

        if (_currentTool is ToolMode.Pen or ToolMode.Highlighter or ToolMode.Shape)
        {
            var activeColor = _currentTool == ToolMode.Highlighter ? _highlighterColor : _penColor;
            SelectColorSwatch(activeColor);
        }
    }

    private void SelectColorSwatch(Color color)
    {
        var swatches = Swatches.Children.OfType<RadioButton>();
        var matching = swatches.FirstOrDefault(s => s.Tag is string hex &&
            (Color)ColorConverter.ConvertFromString(hex) == color);
        if (matching is null)
        {
            CustomColorButton.Tag = color.ToString();
            CustomColorButton.ToolTip = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            CustomColorButton.Background = new SolidColorBrush(color);
            CustomColorButton.Visibility = Visibility.Visible;
            matching = CustomColorButton;
        }

        matching.IsChecked = true;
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

    private void SelectToolButton_Checked(object sender, RoutedEventArgs e)
    {
        _currentTool = ToolMode.Select;
        ApplyDrawingAttributes();
    }

    private void ShapeToolButton_Click(object sender, RoutedEventArgs e)
    {
        if (ShapeToolMenu is null || ShapeToolButton is null)
        {
            return;
        }

        var currentTag = _currentShapeKind.ToString();
        foreach (var item in ShapeToolMenu.Items.OfType<MenuItem>())
        {
            item.IsCheckable = true;
            item.IsChecked = _currentTool == ToolMode.Shape &&
                             string.Equals(item.Tag as string, currentTag, StringComparison.OrdinalIgnoreCase);
        }

        ShapeToolMenu.PlacementTarget = ShapeToolButton;
        ShapeToolMenu.Placement = PlacementMode.Bottom;
        ShapeToolMenu.IsOpen = true;
    }

    private void ShapeKindMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } &&
            Enum.TryParse<ShapeKind>(tag, ignoreCase: true, out var kind))
        {
            ActivateShapeTool(kind);
        }
    }

    private void ActivateShapeTool(ShapeKind kind)
    {
        _currentShapeKind = kind;
        _currentTool = ToolMode.Shape;

        PenToolButton.IsChecked = false;
        HighlighterToolButton.IsChecked = false;
        StrokeEraserToolButton.IsChecked = false;
        PointEraserToolButton.IsChecked = false;
        SelectToolButton.IsChecked = false;
        PanToolButton.IsChecked = false;

        SyncControlsToCurrentTool();
        ApplyDrawingAttributes();
    }

    private void ToolStripGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateToolIndicator(animate: false);
    }

    private FrameworkElement? GetActiveToolElement() => _currentTool switch
    {
        ToolMode.Pen => PenToolButton,
        ToolMode.Highlighter => HighlighterToolButton,
        ToolMode.StrokeEraser => StrokeEraserToolButton,
        ToolMode.PointEraser => PointEraserToolButton,
        ToolMode.Select => SelectToolButton,
        ToolMode.Pan => PanToolButton,
        ToolMode.Shape => ShapeToolButton,
        _ => PenToolButton
    };

    private void UpdateToolIndicator(bool animate)
    {
        if (!IsLoaded || ToolStripGrid is null || ActiveToolIndicator is null || ToolIndicatorTransform is null)
        {
            return;
        }

        var target = GetActiveToolElement();
        if (target is null || target.ActualWidth <= 0)
        {
            return;
        }

        var position = target.TranslatePoint(new Point(0, 0), ToolStripGrid);
        var targetX = position.X;
        var targetWidth = target.ActualWidth;

        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            ToolIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
            ActiveToolIndicator.BeginAnimation(WidthProperty, null);
            ToolIndicatorTransform.X = targetX;
            ActiveToolIndicator.Width = targetWidth;
            return;
        }

        var duration = TimeSpan.FromMilliseconds(220);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        ToolIndicatorTransform.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(targetX, duration) { EasingFunction = ease });

        ActiveToolIndicator.BeginAnimation(
            WidthProperty,
            new DoubleAnimation(targetWidth, duration) { EasingFunction = ease });
    }

    private void UpdateShapeButtonAppearance()
    {
        if (ShapeToolButton is null)
        {
            return;
        }

        ShapeToolButton.Background = Brushes.Transparent;
        if (_currentTool == ToolMode.Shape)
        {
            ShapeToolButton.Foreground = GetThemeBrush("ActiveToolForegroundBrush", Brushes.White);
            ShapeToolButton.FontWeight = FontWeights.SemiBold;
        }
        else
        {
            ShapeToolButton.Foreground = GetThemeBrush("TextPrimaryBrush", Brushes.Black);
            ShapeToolButton.FontWeight = FontWeights.Normal;
        }

        UpdateToolIndicator(animate: true);
    }

    private void DrawingCanvas_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_currentTool != ToolMode.Shape || _currentPage is null ||
            _currentPage.ActiveLayer.IsLocked || !_currentPage.ActiveLayer.IsVisible)
        {
            return;
        }

        _shapeStartPoint = ClampToPage(e.GetPosition(DrawingCanvas));
        _isDrawingShape = true;
        DrawingCanvas.CaptureMouse();

        ShapePreviewLine.Stroke = new SolidColorBrush(_penColor);
        ShapePreviewLine.StrokeThickness = _penSize;
        ShapePreviewLine.Points = new PointCollection([_shapeStartPoint]);
        ShapePreviewLine.Visibility = Visibility.Visible;
        e.Handled = true;
    }

    private void DrawingCanvas_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDrawingShape || _currentTool != ToolMode.Shape)
        {
            return;
        }

        var current = ClampToPage(e.GetPosition(DrawingCanvas));
        var constrain = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var points = ShapeStrokeBuilder.BuildPoints(_currentShapeKind, _shapeStartPoint, current, constrain, PageBounds);
        ShapePreviewLine.Points = new PointCollection(points);
        e.Handled = true;
    }

    private void DrawingCanvas_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDrawingShape)
        {
            return;
        }

        var endPoint = ClampToPage(e.GetPosition(DrawingCanvas));
        var constrain = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        CancelShapePreview();

        var dx = endPoint.X - _shapeStartPoint.X;
        var dy = endPoint.Y - _shapeStartPoint.Y;
        if (Math.Sqrt(dx * dx + dy * dy) >= 3.0)
        {
            var stroke = ShapeStrokeBuilder.CreateStroke(
                _currentShapeKind,
                _shapeStartPoint,
                endPoint,
                _penColor,
                _penSize,
                constrain, PageBounds);
            DrawingCanvas.Strokes.Add(stroke);
        }

        e.Handled = true;
    }

    private void CancelShapePreview()
    {
        var release = _isDrawingShape;
        _isDrawingShape = false;
        if (release && DrawingCanvas is not null && DrawingCanvas.IsMouseCaptured)
        {
            DrawingCanvas.ReleaseMouseCapture();
        }

        if (_currentPage is not null)
        {
            ShapePreviewLine.Visibility = Visibility.Collapsed;
            ShapePreviewLine.Points.Clear();
        }
    }

    private static readonly Rect PageBounds = new(0, 0, PageWidth, PageHeight);

    private static Point ClampToPage(Point pt) =>
        new(Math.Clamp(pt.X, 0, PageWidth), Math.Clamp(pt.Y, 0, PageHeight));

    private void DrawingCanvas_SelectionMoving(object sender, InkCanvasSelectionEditingEventArgs e)
    {
        var dx = e.NewRectangle.X - e.OldRectangle.X;
        var dy = e.NewRectangle.Y - e.OldRectangle.Y;
        if (Math.Abs(dx) < 0.01 && Math.Abs(dy) < 0.01)
        {
            _pendingTransformChange = null;
            return;
        }

        var selected = DrawingCanvas.GetSelectedStrokes().ToList();
        if (selected.Count == 0)
        {
            _pendingTransformChange = null;
            return;
        }

        var forward = Matrix.Identity;
        forward.Translate(dx, dy);

        var inverse = Matrix.Identity;
        inverse.Translate(-dx, -dy);

        _pendingTransformChange = new StrokeTransformChange(_currentPage!.ActiveLayer, selected, forward, inverse);
    }

    private void DrawingCanvas_SelectionMoved(object? sender, EventArgs e)
    {
        CommitPendingTransformChange();
    }

    private void DrawingCanvas_SelectionResizing(object sender, InkCanvasSelectionEditingEventArgs e)
    {
        var oldRect = e.OldRectangle;
        var newRect = e.NewRectangle;
        if (oldRect.Width < 0.01 || oldRect.Height < 0.01 || newRect.Width < 0.01 || newRect.Height < 0.01)
        {
            _pendingTransformChange = null;
            return;
        }

        var selected = DrawingCanvas.GetSelectedStrokes().ToList();
        if (selected.Count == 0)
        {
            _pendingTransformChange = null;
            return;
        }

        var scaleX = newRect.Width / oldRect.Width;
        var scaleY = newRect.Height / oldRect.Height;

        var forward = Matrix.Identity;
        forward.Translate(-oldRect.X, -oldRect.Y);
        forward.Scale(scaleX, scaleY);
        forward.Translate(newRect.X, newRect.Y);

        var inverse = forward;
        if (!inverse.HasInverse)
        {
            _pendingTransformChange = null;
            return;
        }

        inverse.Invert();
        _pendingTransformChange = new StrokeTransformChange(_currentPage!.ActiveLayer, selected, forward, inverse);
    }

    private void DrawingCanvas_SelectionResized(object? sender, EventArgs e)
    {
        CommitPendingTransformChange();
    }

    private void CommitPendingTransformChange()
    {
        if (_currentPage is null || _pendingTransformChange is null)
        {
            _pendingTransformChange = null;
            return;
        }

        var transformChange = _pendingTransformChange;
        _pendingTransformChange = null;

        _currentPage.UndoStack.Push(transformChange);
        _currentPage.RedoStack.Clear();
        _dirtyPageIds.Add(_currentPage.Id);
        _dirtyThumbnailPageIds.Add(_currentPage.Id);

        ScheduleAutoSave();
        UpdateHistoryButtons();
        UpdateStatusBar();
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
            if (_currentTool is ToolMode.StrokeEraser or ToolMode.PointEraser or ToolMode.Select or ToolMode.Pan)
            {
                PenToolButton.IsChecked = true;
                return;
            }
        }

        ApplyDrawingAttributes();
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_currentPage is null || SizeValueText is null)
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

        if (_currentTool is not ToolMode.StrokeEraser and not ToolMode.Select)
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

        var action = _currentPage.UndoStack.Pop();
        ClearInkSelection();

        _isApplyingHistory = true;
        try
        {
            action.Undo();
        }
        finally
        {
            _isApplyingHistory = false;
        }

        _currentPage.RedoStack.Push(action);
        _currentPage.RefreshStrokeCount();
        _dirtyPageIds.Add(_currentPage.Id);
        _dirtyThumbnailPageIds.Add(_currentPage.Id);
        ScheduleAutoSave();
        UpdateHistoryButtons();
        UpdateStatusBar();
    }

    private void Redo()
    {
        if (_currentPage is null || _currentPage.RedoStack.Count == 0)
        {
            return;
        }

        var action = _currentPage.RedoStack.Pop();
        ClearInkSelection();

        _isApplyingHistory = true;
        try
        {
            action.Redo();
        }
        finally
        {
            _isApplyingHistory = false;
        }

        _currentPage.UndoStack.Push(action);
        _currentPage.RefreshStrokeCount();
        _dirtyPageIds.Add(_currentPage.Id);
        _dirtyThumbnailPageIds.Add(_currentPage.Id);
        ScheduleAutoSave();
        UpdateHistoryButtons();
        UpdateStatusBar();
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is null || _currentPage.ActiveLayer.IsLocked || !_currentPage.ActiveLayer.IsVisible || DrawingCanvas.Strokes.Count == 0)
        {
            return;
        }

        DrawingCanvas.Strokes.Clear();
    }

    private void ExportMenuButton_Click(object sender, RoutedEventArgs e)
    {
        if (ExportMenuButton?.ContextMenu is not { } menu)
        {
            return;
        }

        menu.PlacementTarget = ExportMenuButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void ToolbarOverflowButton_Click(object sender, RoutedEventArgs e)
    {
        if (ToolbarOverflowMenu is null || ToolbarOverflowButton is null)
        {
            return;
        }

        ContinuousMenu.IsChecked = _continuous;
        AutoAppendMenu.IsEnabled = _continuous;
        AutoAppendMenu.IsChecked = AutoAppend.IsChecked == true;
        OverflowClearMenuItem.IsEnabled = ClearButton.IsEnabled;

        if (OverflowPaperMenuItem is not null && _currentPage is not null)
        {
            var currentTag = _currentPage.PaperStyle.ToString();
            foreach (var item in OverflowPaperMenuItem.Items.OfType<MenuItem>())
            {
                item.IsCheckable = true;
                item.IsChecked = string.Equals(item.Tag as string, currentTag, StringComparison.OrdinalIgnoreCase);
            }
        }

        if (ThemeSubMenuItem is not null)
        {
            var currentThemeTag = ThemeManager.CurrentPreference.ToString();
            foreach (var item in ThemeSubMenuItem.Items.OfType<MenuItem>())
            {
                item.IsCheckable = true;
                item.IsChecked = string.Equals(item.Tag as string, currentThemeTag, StringComparison.OrdinalIgnoreCase);
            }
        }

        ToolbarOverflowMenu.PlacementTarget = ToolbarOverflowButton;
        ToolbarOverflowMenu.Placement = PlacementMode.Bottom;
        ToolbarOverflowMenu.IsOpen = true;
    }

    private void TopToolbar_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var width = e.NewSize.Width;
        // Keep the tools and both panel toggles accessible at the minimum window size.
        SingleCaption.Visibility = ContinuousCaption.Visibility = width < 1140 ? Visibility.Collapsed : Visibility.Visible;
        HeadingTitle.MaxWidth = Math.Max(70, Math.Min(236, width / 2 - 320));
        SaveStatusText.MaxWidth = width < 920 ? 86 : width < 1180 ? 142 : 172;
        ModeSwitcher.Margin = width < 1140 ? new Thickness(0, 0, 115, 0) : new Thickness(0);
        var compact = width < 1180;
        Resources["ToolWidth"] = width < 910 ? 34.0 : compact ? 42.0 : width < 1280 ? 59.0 : 66.0;
        Resources["ToolLabels"] = compact ? Visibility.Collapsed : Visibility.Visible;
        SizeLabelText.Visibility = width < 1090 ? Visibility.Collapsed : Visibility.Visible;
        SizeSlider.Width = width < 980 ? 54 : width < 1220 ? 75 : 96;
        var showClear = width >= 1060 ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.Visibility = ActionsDivider.Visibility = showClear;
        Swatches.Visibility = width < 875 ? Visibility.Collapsed : Visibility.Visible;
        PressureStatusText.Visibility = width < 1100 ? Visibility.Collapsed : Visibility.Visible;
        StrokeCountText.Visibility = width < 870 ? Visibility.Collapsed : Visibility.Visible;
        foreach (var button in Swatches.Children.OfType<RadioButton>())
        {
            button.Width = button.Height = width < 980 ? 21 : 27;
            button.Margin = new Thickness(width < 980 ? 0 : 2, 0, width < 980 ? 0 : 2, 0);
        }
    }

    private void AboutMenu_Click(object sender, RoutedEventArgs e)
    {
        var versionInfo = GetAppVersionInfo();
        MessageBox.Show(
            this,
            $"DcInk — Ứng dụng ghi chú bài học và bản vẽ offline\n\n" +
            $"Phiên bản: {versionInfo}\n" +
            $"Thư mục dữ liệu: {NotebookStorage.DefaultDataDirectory}",
            "Giới thiệu DcInk",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    public static string GetAppVersionInfo()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVersion))
        {
            return infoVersion;
        }

        return assembly.GetName().Version?.ToString() ?? "1.0.0";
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

        var bitmap = PdfExporter.RenderPageToBitmap(
            _currentPage,
            PageWidth,
            PageHeight,
            192.0);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = File.Create(dialog.FileName);
        encoder.Save(stream);
        SetSaveStatus("Đã xuất PNG", SaveOkBrush);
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
            SetSaveStatus($"Đã xuất PDF ({_pages.Count} trang)", SaveOkBrush);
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

    private void SidebarToggleButton_Changed(object sender, RoutedEventArgs e)
    {
        if (PageSidebarBorder is null || SidebarToggleButton is null)
        {
            return;
        }

        if (!_updatingFocus) FocusButton.IsChecked = false;
        AnimatePanel(PageSidebarBorder, SidebarToggleButton.IsChecked == true);
    }

    private void FitPageButton_Click(object sender, RoutedEventArgs e) => FitCurrentPage();

    private void FitCurrentPage()
    {
        ApplyFitToPage();
        RevealCurrentPage();
    }

    private void ResetZoomButton_Click(object sender, RoutedEventArgs e) => SetZoom(1.0, isFitToPage: false);

    private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUpdatingZoomControl || _currentPage is null)
        {
            return;
        }

        SetZoom(e.NewValue / 100.0, isFitToPage: false);
    }

    private void ApplyFitToPage()
    {
        if (_currentPage is null || CanvasScrollViewer.ActualWidth < 1 || CanvasScrollViewer.ActualHeight < 1) return;
        var width = CanvasScrollViewer.ActualWidth - 2 * PageLayout.Margin - (_continuous ? 18 : 2);
        var height = CanvasScrollViewer.ActualHeight - 2 * PageLayout.Margin - (_continuous ? PageLayout.EndSpace : 0) - 2;
        SetZoom(Math.Min(width / PageWidth, height / PageHeight), isFitToPage: true);
    }

    private void SetZoom(double zoomFactor, bool isFitToPage, Point? pointer = null)
    {
        if (_currentPage is null || CanvasScrollViewer is null) return;
        _isFitToPage = isFitToPage;
        _zoomFactor = Math.Clamp(zoomFactor, MinZoom, MaxZoom);
        ResizeDeck(pointer);

        var percent = Math.Round(_zoomFactor * 100.0);
        _isUpdatingZoomControl = true;
        try
        {
            ZoomSlider.Value = Math.Clamp(percent, ZoomSlider.Minimum, ZoomSlider.Maximum);
        }
        finally
        {
            _isUpdatingZoomControl = false;
        }

        ZoomValueText.Text = $"{percent:0}%";

        if (FitPageButton is not null)
        {
            FitPageButton.Background = _isFitToPage ? ActiveButtonBrush : Brushes.Transparent;
        }

        if (ResetZoomButton is not null)
        {
            ResetZoomButton.Background = !_isFitToPage && Math.Abs(_zoomFactor - 1.0) < 0.005
                ? ActiveButtonBrush
                : Brushes.Transparent;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // F10 normally arrives as a system key for activating the menu bar.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (IsEditing && !_isDrawingShape && e.Key != Key.Escape) return;
        if (_isDrawingShape && e.Key is not (Key.LeftShift or Key.RightShift or Key.Escape))
        {
            CancelShapePreview();
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.F:
                    OpenPageFinder();
                    e.Handled = true;
                    return;
                case Key.D:
                    DuplicatePage(_currentPage);
                    e.Handled = true;
                    return;
                case Key.Z:
                    Undo();
                    e.Handled = true;
                    return;
                case Key.Y:
                    Redo();
                    e.Handled = true;
                    return;
                case Key.S:
                    SaveNotebookNow();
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
                case Key.D0:
                case Key.NumPad0:
                    FitCurrentPage();
                    e.Handled = true;
                    return;
                case Key.D1:
                case Key.NumPad1:
                    SetZoom(1.0, isFitToPage: false);
                    e.Handled = true;
                    return;
                case Key.OemPlus:
                case Key.Add:
                    SetZoom(_zoomFactor + 0.1, isFitToPage: false);
                    e.Handled = true;
                    return;
                case Key.OemMinus:
                case Key.Subtract:
                    SetZoom(_zoomFactor - 0.1, isFitToPage: false);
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
            switch (key)
            {
                case Key.F8:
                    TogglePageMode();
                    e.Handled = true;
                    return;
                case Key.PageDown when _continuous:
                case Key.PageUp when _continuous:
                    if (!e.IsRepeat || key == Key.PageUp || !IsAtEnd)
                        BrowseBy((key == Key.PageDown ? 1 : -1) * CanvasScrollViewer.ViewportHeight * 0.88);
                    e.Handled = true;
                    return;
                case Key.F1:
                    ShowShortcuts();
                    e.Handled = true;
                    return;
                case Key.F11:
                    ToggleFocus();
                    e.Handled = true;
                    return;
                case Key.H:
                    PanToolButton.IsChecked = true;
                    e.Handled = true;
                    return;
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
                case Key.L:
                    SelectToolButton.IsChecked = true;
                    e.Handled = true;
                    return;
                case Key.S:
                    ActivateShapeTool(_currentShapeKind);
                    e.Handled = true;
                    return;
                case Key.Escape:
                    if (_isDrawingShape)
                    {
                        CancelShapePreview();
                        e.Handled = true;
                        return;
                    }
                    if (DrawingCanvas.GetSelectedStrokes().Count > 0)
                    {
                        DrawingCanvas.Select(new StrokeCollection());
                        e.Handled = true;
                    }
                    else if (_panOrigin is not null)
                    {
                        EndPan();
                        e.Handled = true;
                    }
                    else if (FocusButton.IsChecked == true)
                    {
                        ToggleFocus();
                        e.Handled = true;
                    }
                    return;
                case Key.F2:
                    if (_currentPage is not null)
                    {
                        RenamePage(_currentPage);
                    }
                    e.Handled = true;
                    return;
                case Key.F9:
                    SidebarToggleButton.IsChecked = SidebarToggleButton.IsChecked != true;
                    e.Handled = true;
                    return;
                case Key.F10:
                    LayerPanelToggleButton.IsChecked = LayerPanelToggleButton.IsChecked != true;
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

    private void UpdateStatusBar()
    {
        var pageIndex = _currentPage is not null ? _pages.IndexOf(_currentPage) : 0;
        if (PageCounterText is not null)
        {
            PageCounterText.Text = $"{pageIndex + 1} / {Math.Max(1, _pages.Count)}";
        }

        if (PrevPageButton is not null)
        {
            PrevPageButton.IsEnabled = pageIndex > 0;
        }

        if (NextPageButton is not null)
        {
            NextPageButton.IsEnabled = pageIndex >= 0 && pageIndex < _pages.Count - 1;
        }

        if (ClearButton is not null)
        {
            ClearButton.IsEnabled = _currentPage?.ActiveLayer is { IsLocked: false, IsVisible: true, Strokes.Count: > 0 };
        }

        if (StatusToolText is not null)
        {
            var toolName = _currentTool switch
            {
                ToolMode.Pen => "Bút",
                ToolMode.Highlighter => "Đánh dấu",
                ToolMode.StrokeEraser => "Tẩy nét",
                ToolMode.PointEraser => "Tẩy điểm",
                ToolMode.Select => "Chọn vùng",
                ToolMode.Pan => "Kéo khung nhìn",
                ToolMode.Shape => $"Hình: {ShapeStrokeBuilder.GetDisplayName(_currentShapeKind)}",
                _ => "Bút"
            };

            var layerInfo = _currentPage is not null
                ? _currentPage.ActiveLayer.IsLocked
                    ? $"{_currentPage.ActiveLayer.Name} (khóa)"
                    : _currentPage.ActiveLayer.Name
                : "Lớp 1";

            StatusToolText.Text = $"{toolName}  ·  {_currentPage?.PaperStyleLabel}  ·  {layerInfo}";
        }

        if (StrokeCountText is not null && _currentPage is not null)
        {
            StrokeCountText.Text = $"{_currentPage.StrokeCount} nét";
        }
    }
}
