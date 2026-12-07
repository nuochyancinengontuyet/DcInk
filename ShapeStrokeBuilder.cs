using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace DcInk;

public enum ShapeKind
{
    Line,
    Arrow,
    Rectangle
}

public static class ShapeStrokeBuilder
{
    public static List<Point> BuildPoints(ShapeKind kind, Point start, Point end, bool constrain = false)
    {
        if (constrain)
        {
            end = ApplyConstraint(kind, start, end);
        }

        return kind switch
        {
            ShapeKind.Line => BuildSegmentPoints(start, end),
            ShapeKind.Arrow => BuildArrowPoints(start, end),
            ShapeKind.Rectangle => BuildRectanglePoints(start, end),
            _ => BuildSegmentPoints(start, end)
        };
    }

    public static Stroke CreateStroke(
        ShapeKind kind,
        Point start,
        Point end,
        Color color,
        double thickness,
        bool constrain = false)
    {
        var points = BuildPoints(kind, start, end, constrain);
        var stylusPoints = new StylusPointCollection(points.Count);
        foreach (var pt in points)
        {
            stylusPoints.Add(new StylusPoint(pt.X, pt.Y, 0.5f));
        }

        var attributes = new DrawingAttributes
        {
            Color = color,
            Width = thickness,
            Height = thickness,
            FitToCurve = false,
            IgnorePressure = true,
            IsHighlighter = false,
            StylusTip = StylusTip.Ellipse
        };

        return new Stroke(stylusPoints, attributes);
    }

    public static string GetDisplayName(ShapeKind kind) => kind switch
    {
        ShapeKind.Line => "Đường thẳng",
        ShapeKind.Arrow => "Mũi tên",
        ShapeKind.Rectangle => "Chữ nhật",
        _ => "Hình"
    };

    private static Point ApplyConstraint(ShapeKind kind, Point start, Point end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;

        if (kind == ShapeKind.Rectangle)
        {
            var side = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new Point(
                start.X + (dx >= 0 ? side : -side),
                start.Y + (dy >= 0 ? side : -side));
        }

        // Snap Line/Arrow to 15-degree increments (includes 0°, 45°, 90°)
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.001)
        {
            return end;
        }

        var angle = Math.Atan2(dy, dx);
        var step = Math.PI / 12.0; // 15 degrees
        var snapped = Math.Round(angle / step) * step;
        return new Point(
            start.X + Math.Cos(snapped) * length,
            start.Y + Math.Sin(snapped) * length);
    }

    private static List<Point> BuildSegmentPoints(Point a, Point b)
    {
        var points = new List<Point>();
        AppendSampledSegment(points, a, b, includeStart: true);
        return points;
    }

    private static List<Point> BuildRectanglePoints(Point start, Point end)
    {
        var p1 = new Point(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y));
        var p2 = new Point(Math.Max(start.X, end.X), Math.Min(start.Y, end.Y));
        var p3 = new Point(Math.Max(start.X, end.X), Math.Max(start.Y, end.Y));
        var p4 = new Point(Math.Min(start.X, end.X), Math.Max(start.Y, end.Y));

        var points = new List<Point>();
        AppendSampledSegment(points, p1, p2, includeStart: true);
        AppendSampledSegment(points, p2, p3, includeStart: false);
        AppendSampledSegment(points, p3, p4, includeStart: false);
        AppendSampledSegment(points, p4, p1, includeStart: false);
        return points;
    }

    private static List<Point> BuildArrowPoints(Point start, Point end)
    {
        var points = new List<Point>();
        AppendSampledSegment(points, start, end, includeStart: true);

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 4.0)
        {
            return points;
        }

        var headLength = Math.Clamp(length * 0.22, 12.0, 26.0);
        var angle = Math.Atan2(dy, dx);
        const double wingAngle = Math.PI / 6.5; // ~28 degrees

        var leftWing = new Point(
            end.X - headLength * Math.Cos(angle - wingAngle),
            end.Y - headLength * Math.Sin(angle - wingAngle));

        var rightWing = new Point(
            end.X - headLength * Math.Cos(angle + wingAngle),
            end.Y - headLength * Math.Sin(angle + wingAngle));

        AppendSampledSegment(points, end, leftWing, includeStart: false);
        AppendSampledSegment(points, leftWing, end, includeStart: false);
        AppendSampledSegment(points, end, rightWing, includeStart: false);
        return points;
    }

    private static void AppendSampledSegment(List<Point> output, Point a, Point b, bool includeStart)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        var steps = Math.Max(1, (int)Math.Ceiling(length / 16.0));

        var startIndex = includeStart ? 0 : 1;
        for (var i = startIndex; i <= steps; i++)
        {
            var t = (double)i / steps;
            output.Add(new Point(a.X + dx * t, a.Y + dy * t));
        }
    }
}
