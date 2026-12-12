using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DcInk;

public partial class MainWindow
{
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

    private void Viewport_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_panOrigin is not null || _isDrawingShape ||
            (e.ChangedButton != MouseButton.Middle && !(_currentTool == ToolMode.Pan && e.ChangedButton == MouseButton.Left)) ||
            e.OriginalSource is not Visual source || FindVisualParent<ScrollBar>(source) is not null)
        {
            return;
        }

        if (!CanvasScrollViewer.CaptureMouse()) return;
        _panOrigin = e.GetPosition(CanvasScrollViewer);
        _initialOffsets = new Vector(CanvasScrollViewer.HorizontalOffset, CanvasScrollViewer.VerticalOffset);
        _panButton = e.ChangedButton;
        CanvasScrollViewer.Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (_panOrigin is not { } origin) return;

        var offset = _initialOffsets - (e.GetPosition(CanvasScrollViewer) - origin);
        CanvasScrollViewer.ScrollToHorizontalOffset(offset.X);
        CanvasScrollViewer.ScrollToVerticalOffset(offset.Y);
        e.Handled = true;
    }

    private void Viewport_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_panOrigin is null || e.ChangedButton != _panButton) return;
        EndPan();
        e.Handled = true;
    }

    private void Viewport_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_panOrigin is not null && !CanvasScrollViewer.IsMouseCaptured) EndPan();
        if (_isDrawingShape && !DrawingCanvas.IsMouseCaptured) CancelShapePreview();
    }

    private void EndPan()
    {
        _panOrigin = null;
        CanvasScrollViewer.Cursor = null;
        if (CanvasScrollViewer.IsMouseCaptured) CanvasScrollViewer.ReleaseMouseCapture();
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
