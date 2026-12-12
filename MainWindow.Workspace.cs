using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DcInk;

public partial class MainWindow
{
    private readonly AppendGesture _appendGesture = new();
    private int? _touchId;
    private bool _releaseToAppend;
    private bool AutoAppendEnabled => _continuous && AutoAppend.IsChecked == true;
    private bool IsAtEnd => CanvasScrollViewer.VerticalOffset >= CanvasScrollViewer.ScrollableHeight - 1;
    private Point? _panOrigin;
    private Vector _initialOffsets;
    private MouseButton _panButton;
    private bool _updatingFocus;
    private bool _restorePages;
    private bool _restoreLayers;

    private void PageHeading_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is not null) RenamePage(_currentPage);
    }

    private void FocusButton_Click(object sender, RoutedEventArgs e) =>
        SetFocusMode(FocusButton.IsChecked == true);

    private void ToggleFocus()
    {
        FocusButton.IsChecked = FocusButton.IsChecked != true;
        SetFocusMode(FocusButton.IsChecked == true);
    }

    private void SetFocusMode(bool focus)
    {
        if (focus)
        {
            _restorePages = SidebarToggleButton.IsChecked == true;
            _restoreLayers = LayerPanelToggleButton.IsChecked == true;
        }

        _updatingFocus = true;
        try
        {
            SidebarToggleButton.IsChecked = !focus && _restorePages;
            LayerPanelToggleButton.IsChecked = !focus && _restoreLayers;
        }
        finally
        {
            _updatingFocus = false;
        }
    }

    private void PanToolButton_Checked(object sender, RoutedEventArgs e)
    {
        _currentTool = ToolMode.Pan;
        ApplyDrawingAttributes();
    }

    private void CanvasScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (IsEditing || _panOrigin is not null) { e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            var step = e.Delta > 0 ? 0.1 : -0.1;
            SetZoom(_zoomFactor + step, isFitToPage: false, e.GetPosition(CanvasScrollViewer));
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.None && e.Delta != 0)
        {
            BrowseBy(-e.Delta * 0.9);
            e.Handled = true;
        }
    }

    private void BrowseBy(double delta)
    {
        if (IsEditing || _panOrigin is not null) return;
        var current = _scrolling ? _scrollTarget : CanvasScrollViewer.VerticalOffset;
        var end = CanvasScrollViewer.ScrollableHeight;
        if (AutoAppendEnabled && _appendGesture.Wheel(delta, IsAtEnd && current >= end - 1, Environment.TickCount64))
        {
            AppendAtEnd();
            return;
        }

        var target = Math.Clamp(current + delta, 0, end);
        if (target != current) ScrollSmoothly(target, navigate: false);
    }

    private void AppendAtEnd()
    {
        _appendGesture.Hold(Environment.TickCount64);
        CreateNewPage(atEnd: true);
    }

    private void EndOfBook_Click(object sender, RoutedEventArgs e) => AppendAtEnd();

    private void UpdateAppendHint()
    {
        AppendHint.Text = _releaseToAppend ? "Thả để thêm trang" :
            AutoAppendEnabled ? "Cuộn xuống để thêm trang" : "Thêm trang mới";
    }

    private static bool IsControlHit(object source) =>
        source is not Visual visual || visual is ButtonBase or ScrollBar ||
        FindVisualParent<ScrollBar>(visual) is not null || FindVisualParent<ButtonBase>(visual) is not null;

    private void Viewport_MouseDown(object sender, MouseButtonEventArgs e)
    {
        StopScrolling();
        if (_panOrigin is not null || IsEditing || IsControlHit(e.OriginalSource) ||
            (e.ChangedButton != MouseButton.Middle && !(_currentTool == ToolMode.Pan && e.ChangedButton == MouseButton.Left)))
            return;
        if (!CanvasScrollViewer.CaptureMouse()) return;
        _panButton = e.ChangedButton;
        StartPan(e.GetPosition(CanvasScrollViewer));
        e.Handled = true;
    }

    private void StartPan(Point origin)
    {
        _panOrigin = origin;
        _initialOffsets = new Vector(CanvasScrollViewer.HorizontalOffset, CanvasScrollViewer.VerticalOffset);
        CanvasScrollViewer.Cursor = Cursors.SizeAll;
    }

    private void MovePan(Point position)
    {
        if (_panOrigin is not { } origin) return;
        var offset = _initialOffsets - (position - origin);
        CanvasScrollViewer.ScrollToHorizontalOffset(offset.X);
        CanvasScrollViewer.ScrollToVerticalOffset(offset.Y);
        var release = AutoAppendEnabled && offset.Y - CanvasScrollViewer.ScrollableHeight >= AppendGesture.Threshold;
        if (_releaseToAppend == release) return;
        _releaseToAppend = release;
        UpdateAppendHint();
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (_panOrigin is null || _touchId is not null) return;
        MovePan(e.GetPosition(CanvasScrollViewer));
        e.Handled = true;
    }

    private void Viewport_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_panOrigin is null || _touchId is not null || e.ChangedButton != _panButton) return;
        EndPan(commit: true);
        e.Handled = true;
    }

    private void Viewport_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_panOrigin is not null && _touchId is null && !CanvasScrollViewer.IsMouseCaptured) EndPan();
        if (_isDrawingShape && !DrawingCanvas.IsMouseCaptured) CancelShapePreview();
    }

    // In continuous mode a finger pans the notebook; a pen continues to draw.
    private void Viewport_TouchDown(object sender, TouchEventArgs e)
    {
        if (!_continuous || IsControlHit(e.OriginalSource)) return;
        e.Handled = true;
        if (_panOrigin is not null || IsEditing) return;
        StopScrolling();
        if (!CanvasScrollViewer.CaptureTouch(e.TouchDevice)) return;
        _touchId = e.TouchDevice.Id;
        StartPan(e.GetTouchPoint(CanvasScrollViewer).Position);
    }

    private void Viewport_TouchMove(object sender, TouchEventArgs e)
    {
        if (_touchId != e.TouchDevice.Id) return;
        MovePan(e.GetTouchPoint(CanvasScrollViewer).Position);
        e.Handled = true;
    }

    private void Viewport_TouchUp(object sender, TouchEventArgs e)
    {
        if (_touchId != e.TouchDevice.Id) return;
        EndPan(commit: true);
        e.Handled = true;
    }

    private void Viewport_LostTouchCapture(object sender, TouchEventArgs e)
    {
        if (_touchId == e.TouchDevice.Id) EndPan();
    }

    private void EndPan(bool commit = false)
    {
        var append = commit && _releaseToAppend;
        _releaseToAppend = false;
        _panOrigin = null;
        _touchId = null;
        CanvasScrollViewer.Cursor = null;
        CanvasScrollViewer.ReleaseAllTouchCaptures();
        if (CanvasScrollViewer.IsMouseCaptured) CanvasScrollViewer.ReleaseMouseCapture();
        UpdateAppendHint();
        if (append) AppendAtEnd();
    }

    private void ColorPicker_Click(object sender, RoutedEventArgs e)
    {
        var isMarker = _currentTool == ToolMode.Highlighter;
        var picker = new InkColorDialog(isMarker ? _highlighterColor : _penColor) { Owner = this };
        if (picker.ShowDialog() != true) return;

        if (isMarker) _highlighterColor = picker.SelectedColor;
        else _penColor = picker.SelectedColor;
        if (_currentTool is not (ToolMode.Shape or ToolMode.Highlighter)) PenToolButton.IsChecked = true;
        SelectColorSwatch(picker.SelectedColor);
        ApplyDrawingAttributes();
    }

    private void Help_Click(object sender, RoutedEventArgs e) => ShowShortcuts();

    private void ShowShortcuts()
    {
        MessageBox.Show(this, """
            VẼ VÀ CHỈNH SỬA
            B    Bút                M    Đánh dấu         S    Hình
            E    Tẩy nét          D     Tẩy điểm           L    Chọn vùng
            Shift + kéo    Căn góc, vẽ hình vuông, tròn hoặc tam giác đều
            Ctrl + Z    Hoàn tác          Ctrl + Y    Làm lại

            SỔ TRANG
            F8    Từng trang / Cuộn dọc
            PageUp / PageDown    Cuộn lên / xuống trong sổ
            Cuộn qua cuối sổ hoặc kéo lên rồi thả để thêm trang
            Ctrl + F    Tìm trang       Ctrl + N    Trang mới
            Ctrl + D    Nhân bản        F2    Đổi tên
            Ctrl + PageUp / PageDown    Chuyển trang
            Ctrl + S    Lưu ngay        Ctrl + P    Xuất PDF

            KHUNG NHÌN
            H hoặc kéo chuột giữa    Di chuyển khung nhìn
            Ctrl + cuộn chuột    Thu phóng theo con trỏ
            Ctrl + 0    Vừa trang        Ctrl + 1    Kích thước gốc
            F9    Sổ trang        F10    Giấy và lớp vẽ
            F11    Tập trung     Esc    Hủy thao tác hoặc thoát tập trung
            """, "Phím tắt DcInk", MessageBoxButton.OK);
    }
}
