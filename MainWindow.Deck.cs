using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace DcInk;

public partial class MainWindow
{
    private readonly Dictionary<NotebookPage, PageSurface> _surfaces = [];
    private readonly Dictionary<NotebookPage, TextBlock> _dividers = [];
    private PageSurface _activeSurface = null!;
    private InkCanvas DrawingCanvas => _activeSurface.Ink;
    private System.Windows.Shapes.Polyline ShapePreviewLine => _activeSurface.PreviewLine;
    private PageLayout _layout;
    private bool _continuous = true;
    private bool _arranging;
    private bool IsEditing => _currentPage is not null &&
        (_isDrawingShape || DrawingCanvas.IsMouseCaptureWithin || DrawingCanvas.IsStylusCaptureWithin);

    private void ClearInkSelection()
    {
        // InkCanvas.Select switches to selection mode, even for an empty collection.
        if (DrawingCanvas.GetSelectedStrokes().Count != 0)
            DrawingCanvas.Select(new StrokeCollection());
    }

    private void Pages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        var first = e.Action switch
        {
            NotifyCollectionChangedAction.Add => e.NewStartingIndex,
            NotifyCollectionChangedAction.Remove => e.OldStartingIndex,
            NotifyCollectionChangedAction.Move => Math.Min(e.OldStartingIndex, e.NewStartingIndex),
            _ => 0
        };
        for (int i = Math.Max(0, first); i < _pages.Count; i++) _pages[i].Number = i + 1;
    }

    private PageSurface GetSurface(NotebookPage page)
    {
        if (_surfaces.TryGetValue(page, out var existing)) return existing;

        var sheet = new PageSurface(page);
        _surfaces.Add(page, sheet);
        PageDeck.Children.Add(sheet);
        // Activate on the tunneling event, before InkCanvas receives the first point.
        sheet.PreviewMouseDown += Sheet_PreviewDown;
        sheet.PreviewStylusDown += Sheet_PreviewDown;
        // Keyboard focus must not snap an oversized sheet back to its top.
        sheet.RequestBringIntoView += (_, e) => e.Handled = true;
        var ink = sheet.Ink;
        ink.StylusDown += DrawingCanvas_StylusEvent;
        ink.StylusMove += DrawingCanvas_StylusEvent;
        ink.StrokeCollected += DrawingCanvas_StrokeCollected;
        ink.SelectionMoving += DrawingCanvas_SelectionMoving;
        ink.SelectionMoved += DrawingCanvas_SelectionMoved;
        ink.SelectionResizing += DrawingCanvas_SelectionResizing;
        ink.SelectionResized += DrawingCanvas_SelectionResized;
        ink.PreviewMouseLeftButtonDown += DrawingCanvas_PreviewMouseLeftButtonDown;
        ink.PreviewMouseMove += DrawingCanvas_PreviewMouseMove;
        ink.PreviewMouseLeftButtonUp += DrawingCanvas_PreviewMouseLeftButtonUp;
        ConfigureEditor(ink);

        var divider = new TextBlock
        {
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            IsHitTestVisible = false
        };
        divider.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        _dividers.Add(page, divider);
        PageDeck.Children.Add(divider);
        return sheet;
    }

    private void Sheet_PreviewDown(object sender, InputEventArgs e)
    {
        if (sender is not PageSurface sheet || _panOrigin is not null || _touchId is not null ||
            e is StylusEventArgs { StylusDevice.TabletDevice.Type: TabletDeviceType.Touch }) return;
        StopScrolling();
        if (sheet.Page == _currentPage) return;
        if (IsEditing) { e.Handled = true; return; }
        SwitchToPage(sheet.Page, reveal: false);
    }

    private PageLayout MeasureDeck() => new(PageWidth * _zoomFactor, PageHeight * _zoomFactor,
        CanvasScrollViewer.ActualHeight, _pages.Count, _continuous);

    private void ArrangeDeck(double offset)
    {
        if (_currentPage is null || _layout.Count == 0) return;
        PageDeck.Width = _layout.Width;
        PageDeck.Height = _layout.Height;
        EndOfBook.Visibility = _continuous ? Visibility.Visible : Visibility.Collapsed;
        Canvas.SetLeft(EndOfBook, (_layout.Width - EndOfBook.Width) / 2);
        Canvas.SetTop(EndOfBook, _layout.PageTop(_pages.Count - 1) + _layout.SheetHeight + 8);
        ShowVisibleSheets(offset);
    }

    private void ShowVisibleSheets(double offset)
    {
        if (_currentPage is null || _layout.Count != _pages.Count) return;
        var activeIndex = _currentPage.Number - 1;
        var (first, last) = _continuous ? _layout.VisibleRange(offset) : (activeIndex, activeIndex);
        foreach (var page in _surfaces.Keys.ToArray())
        {
            var index = page.Number - 1;
            if (page == _currentPage || (index >= first && index <= last && _pages[index] == page)) continue;

            var old = _surfaces[page];
            old.Disconnect();
            PageDeck.Children.Remove(old);
            PageDeck.Children.Remove(_dividers[page]);
            _surfaces.Remove(page);
            _dividers.Remove(page);
        }

        for (var i = first; i <= last; i++) PlaceSurface(_pages[i], i, offset);
        if (activeIndex < first || activeIndex > last) PlaceSurface(_currentPage, activeIndex, offset);
    }

    private void PlaceSurface(NotebookPage page, int index, double offset)
    {
        var sheet = GetSurface(page);
        var top = _layout.PageTop(index);
        sheet.Zoom.ScaleX = sheet.Zoom.ScaleY = _zoomFactor;
        Canvas.SetLeft(sheet, PageLayout.Margin);
        Canvas.SetTop(sheet, top);
        var divider = _dividers[page];
        var showLabel = _continuous && index > 0 && top - offset >= PageLayout.Gap && top - offset <= _layout.ViewHeight;
        divider.Visibility = showLabel ? Visibility.Visible : Visibility.Collapsed;
        if (divider.Visibility == Visibility.Visible)
        {
            divider.Text = $"—    Trang {page.Number}    —";
            divider.Width = _layout.Width;
            Canvas.SetTop(divider, top - PageLayout.Gap + 10);
        }
    }

    private void RevealCurrentPage(bool animate = true)
    {
        if (_currentPage is null || !IsLoaded) return;
        StopScrolling();
        _layout = MeasureDeck();
        var target = _layout.Start(_currentPage.Number - 1);
        var distance = Math.Abs(CanvasScrollViewer.VerticalOffset - target);
        bool slide = animate && _continuous && distance < 2.5 * _layout.Step;
        ArrangeDeck(slide ? CanvasScrollViewer.VerticalOffset : target);
        if (slide)
        {
            ScrollSmoothly(target, navigate: true);
        }
        else
        {
            CanvasScrollViewer.ScrollToVerticalOffset(target);
            if (animate) AnimateSheetArrival();
        }
    }

    private void ResizeDeck(Point? pointer)
    {
        if (_currentPage is null || !IsLoaded || _arranging) return;
        StopScrolling();
        var previous = _layout;
        _layout = MeasureDeck();
        var view = CanvasScrollViewer;
        var target = _layout.Start(_currentPage.Number - 1);
        var left = view.HorizontalOffset;
        if (previous.Count == _pages.Count && previous.Continuous == _continuous)
        {
            if (pointer is { } cursor)
            {
                var anchorX = cursor.X + left - Math.Max(0, (view.ViewportWidth - previous.Width) / 2);
                left = PageLayout.Margin + (anchorX - PageLayout.Margin) * _layout.SheetWidth / previous.SheetWidth - cursor.X;
                target = previous.Remap(view.VerticalOffset + cursor.Y, _layout) - cursor.Y;
            }
            else
            {
                // Preserve the location inside the sheet through resizing and toolbar zoom.
                var index = _continuous ? _currentPage.Number - 1 : 0;
                var local = view.VerticalOffset - previous.Start(index);
                target += local * _layout.Step / previous.Step;
                var center = view.ViewportWidth / 2;
                left = ((left + center - previous.Width / 2) * _layout.SheetWidth / previous.SheetWidth)
                    + _layout.Width / 2 - center;
                if (previous.Width <= view.ViewportWidth) left = (_layout.Width - view.ViewportWidth) / 2;
            }
        }
        _arranging = true;
        try
        {
            target = Math.Clamp(target, 0, Math.Max(0, _layout.Height - _layout.ViewHeight));
            ArrangeDeck(target);
            view.ScrollToHorizontalOffset(Math.Max(0, left));
            view.ScrollToVerticalOffset(target);
        }
        finally
        {
            _arranging = false;
        }
    }

    private void CanvasScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded || _arranging) return;
        if (_isFitToPage) ApplyFitToPage();
        else ResizeDeck(null);
    }

    private void Viewport_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (!IsLoaded || _arranging || !_continuous || _currentPage is null || e.OriginalSource != CanvasScrollViewer ||
            _layout.Count != _pages.Count || !_layout.Continuous) return;

        ShowVisibleSheets(e.VerticalOffset);
        if (_navigating || IsEditing || e.VerticalChange == 0 || e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0) return;
        var visiblePage = _pages[_layout.Nearest(e.VerticalOffset + e.ViewportHeight / 2)];
        if (visiblePage != _currentPage) SwitchToPage(visiblePage, reveal: false);
    }
}
