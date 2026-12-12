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
    private static readonly Pen CornellDividerPen = CreateFrozenPen("#9FAFDB", 1.5);
    private static readonly Brush DotGridBrush = CreateDotGridBrush();

    private static Pen CreateFrozenPen(string hex, double thickness)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    private static Brush CreateDotGridBrush()
    {
        // One frozen vector tile for the canvas, thumbnails, and high-DPI exports.
        var tile = new Rect(0, 0, 24, 24);
        var dot = new GeometryDrawing(
            new SolidColorBrush(Color.FromRgb(163, 181, 206)),
            null, new EllipseGeometry(new Point(12, 12), 1.35, 1.35));
        var brush = new DrawingBrush(dot)
        {
            Viewbox = tile,
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewport = tile,
            ViewportUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.Tile
        };
        brush.Freeze();
        return brush;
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
            case PaperStyle.Dotted:
                dc.DrawRectangle(DotGridBrush, null, new Rect(0, 0, width, height));
                break;
            case PaperStyle.Cornell:
                DrawCornellLines(dc, width, height);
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

    private static void DrawCornellLines(DrawingContext dc, int width, int height)
    {
        // Leave the title and cue column blank. Rule the notes and summary areas.
        var header = Math.Round(height * 0.10) + 0.5;
        var cue = Math.Round(width * 0.27) + 0.5;
        var summary = Math.Round(height * 0.80) + 0.5;
        const double spacing = 32;
        for (var y = header + spacing; y < summary - 16; y += spacing)
        {
            dc.DrawLine(RuledLinePen, new Point(cue, y), new Point(width, y));
        }
        for (var y = summary + spacing; y < height - 16; y += spacing)
        {
            dc.DrawLine(RuledLinePen, new Point(0, y), new Point(width, y));
        }

        dc.DrawLine(CornellDividerPen, new Point(0, header), new Point(width, header));
        dc.DrawLine(CornellDividerPen, new Point(cue, header), new Point(cue, summary));
        dc.DrawLine(CornellDividerPen, new Point(0, summary), new Point(width, summary));
    }
}
