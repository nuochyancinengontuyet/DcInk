using System.Windows;
using System.Windows.Media;

namespace DcInk;

public static class PaperRenderer
{
    public static readonly Color PaperColor = (Color)ColorConverter.ConvertFromString("#FFFDF9");

    private static readonly Pen RuledLinePen = CreateFrozenPen("#D8E2EE", 1.0);
    private static readonly Pen RuledMarginPen = CreateFrozenPen("#F3C6C6", 1.0);
    private static readonly Pen GridMinorPen = CreateFrozenPen("#E2E8F0", 1.0);
    private static readonly Pen GridMajorPen = CreateFrozenPen("#CBD5E1", 1.0);

    private static Pen CreateFrozenPen(string hex, double thickness)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    public static void DrawPaper(DrawingContext dc, int width, int height, PaperStyle style)
    {
        var backgroundBrush = new SolidColorBrush(PaperColor);
        backgroundBrush.Freeze();
        dc.DrawRectangle(backgroundBrush, null, new Rect(0, 0, width, height));

        switch (style)
        {
            case PaperStyle.Ruled:
                DrawRuledLines(dc, width, height);
                break;
            case PaperStyle.Grid:
                DrawGridLines(dc, width, height);
                break;
        }
    }

    public static Brush CreatePaperBrush(int width, int height, PaperStyle style)
    {
        if (style == PaperStyle.Plain)
        {
            var solid = new SolidColorBrush(PaperColor);
            solid.Freeze();
            return solid;
        }

        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            DrawPaper(dc, width, height, style);
        }

        group.Freeze();
        var brush = new DrawingBrush(group)
        {
            Stretch = Stretch.None,
            AlignmentX = AlignmentX.Left,
            AlignmentY = AlignmentY.Top,
            Viewport = new Rect(0, 0, width, height),
            ViewportUnits = BrushMappingMode.Absolute
        };
        brush.Freeze();
        return brush;
    }

    private static void DrawRuledLines(DrawingContext dc, int width, int height)
    {
        const double lineSpacing = 32.0;
        const double topMargin = 64.0;
        const double leftMargin = 96.0;

        for (var y = topMargin; y < height - 16; y += lineSpacing)
        {
            var snappedY = y + 0.5;
            dc.DrawLine(RuledLinePen, new Point(0, snappedY), new Point(width, snappedY));
        }

        var snappedX = leftMargin + 0.5;
        dc.DrawLine(RuledMarginPen, new Point(snappedX, 0), new Point(snappedX, height));
    }

    private static void DrawGridLines(DrawingContext dc, int width, int height)
    {
        const double cellSize = 28.0;
        const int majorEvery = 4;

        for (var col = 1; col * cellSize < width; col++)
        {
            var x = col * cellSize + 0.5;
            var pen = col % majorEvery == 0 ? GridMajorPen : GridMinorPen;
            dc.DrawLine(pen, new Point(x, 0), new Point(x, height));
        }

        for (var row = 1; row * cellSize < height; row++)
        {
            var y = row * cellSize + 0.5;
            var pen = row % majorEvery == 0 ? GridMajorPen : GridMinorPen;
            dc.DrawLine(pen, new Point(0, y), new Point(width, y));
        }
    }
}
