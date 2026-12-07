using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace DcInk;

public partial class MainWindow : Window
{
    private enum ToolMode
    {
        Pen,
        Highlighter,
        Eraser
    }

    private sealed record StrokeChange(StrokeCollection Added, StrokeCollection Removed);

    private readonly Stack<StrokeChange> _undoStack = new();
    private readonly Stack<StrokeChange> _redoStack = new();

    private ToolMode _currentTool = ToolMode.Pen;
    private Color _penColor = (Color)ColorConverter.ConvertFromString("#1F242D");
    private Color _highlighterColor = (Color)ColorConverter.ConvertFromString("#FACC15");
    private double _penSize = 3;
    private double _highlighterSize = 18;
    private bool _isApplyingHistory;

    public MainWindow()
    {
        InitializeComponent();
        DrawingCanvas.Strokes.StrokesChanged += Strokes_StrokesChanged;
        ApplyDrawingAttributes();
        UpdateHistoryButtons();
        UpdateStatusBar();
    }

    private void Strokes_StrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
    {
        if (!_isApplyingHistory && (e.Added.Count > 0 || e.Removed.Count > 0))
        {
            _undoStack.Push(new StrokeChange(new StrokeCollection(e.Added), new StrokeCollection(e.Removed)));
            _redoStack.Clear();
            UpdateHistoryButtons();
        }

        UpdateStatusBar();
    }

    private void ApplyDrawingAttributes()
    {
        if (DrawingCanvas is null)
        {
            return;
        }

        if (_currentTool == ToolMode.Eraser)
        {
            DrawingCanvas.EditingMode = InkCanvasEditingMode.EraseByStroke;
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
        if (SizeSlider is null || SizeValueText is null)
        {
            return;
        }

        var size = _currentTool == ToolMode.Highlighter ? _highlighterSize : _penSize;
        SizeSlider.Value = size;
        SizeValueText.Text = $"{(int)size} px";

        var activeColor = _currentTool == ToolMode.Highlighter ? _highlighterColor : _penColor;
        SelectColorSwatch(activeColor);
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
            if (swatch.Tag is string hex &&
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

    private void EraserToolButton_Checked(object sender, RoutedEventArgs e)
    {
        _currentTool = ToolMode.Eraser;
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
            if (_currentTool == ToolMode.Eraser)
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

        if (_currentTool == ToolMode.Highlighter)
        {
            _highlighterSize = size;
        }
        else
        {
            _penSize = size;
        }

        if (_currentTool != ToolMode.Eraser)
        {
            ApplyDrawingAttributes();
        }
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e) => Undo();

    private void RedoButton_Click(object sender, RoutedEventArgs e) => Redo();

    private void Undo()
    {
        if (_undoStack.Count == 0)
        {
            return;
        }

        var change = _undoStack.Pop();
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

        _redoStack.Push(change);
        UpdateHistoryButtons();
        UpdateStatusBar();
    }

    private void Redo()
    {
        if (_redoStack.Count == 0)
        {
            return;
        }

        var change = _redoStack.Pop();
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

        _undoStack.Push(change);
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

    private void ExportButton_Click(object sender, RoutedEventArgs e) => ExportPng();

    private void ExportPng()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Xuất bản vẽ PNG",
            Filter = "PNG Image (*.png)|*.png",
            FileName = $"DcInk-{DateTime.Now:yyyyMMdd-HHmmss}.png"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var width = Math.Max(1, (int)Math.Ceiling(DrawingCanvas.ActualWidth));
        var height = Math.Max(1, (int)Math.Ceiling(DrawingCanvas.ActualHeight));

        var dpi = VisualTreeHelper.GetDpi(DrawingCanvas);
        var renderTarget = new RenderTargetBitmap(
            (int)Math.Ceiling(width * dpi.DpiScaleX),
            (int)Math.Ceiling(height * dpi.DpiScaleY),
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);

        renderTarget.Render(DrawingCanvas);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(renderTarget));

        using var stream = File.Create(dialog.FileName);
        encoder.Save(stream);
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
                    EraserToolButton.IsChecked = true;
                    e.Handled = true;
                    return;
            }
        }
    }

    private void UpdateHistoryButtons()
    {
        if (UndoButton is not null)
        {
            UndoButton.IsEnabled = _undoStack.Count > 0;
        }

        if (RedoButton is not null)
        {
            RedoButton.IsEnabled = _redoStack.Count > 0;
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
                ToolMode.Eraser => "Tẩy nét",
                _ => "Bút"
            };

            StatusToolText.Text = $"Công cụ: {toolName} · Hỗ trợ chuột và bút cảm ứng";
        }

        if (StrokeCountText is not null && DrawingCanvas is not null)
        {
            StrokeCountText.Text = $"{DrawingCanvas.Strokes.Count} nét";
        }
    }
}
