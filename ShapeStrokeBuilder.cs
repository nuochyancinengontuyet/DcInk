using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace DcInk;

public enum ShapeKind
{
    Line,
    Arrow,
    Rectangle,
    Ellipse,
    Triangle
}

public static class ShapeStrokeBuilder
{
    public static List<Point> BuildPoints(ShapeKind kind, Point start, Point end, bool constrain = false, Rect? pageBounds = null)
    {
        if (constrain)
        {
            end = ApplyConstraint(kind, start, end);
            if (pageBounds is { } bounds && !bounds.Contains(end))
            {
                // Scale the constrained vector uniformly to preserve the angle or aspect ratio.
                var v = end - start;
                var scale = 1.0;
                if (v.X > 0) scale = Math.Min(scale, (bounds.Right - start.X) / v.X);
                if (v.X < 0) scale = Math.Min(scale, (bounds.Left - start.X) / v.X);
                if (v.Y > 0) scale = Math.Min(scale, (bounds.Bottom - start.Y) / v.Y);
                if (v.Y < 0) scale = Math.Min(scale, (bounds.Top - start.Y) / v.Y);
                end = start + v * scale;
            }
        }

        return kind switch
        {
            ShapeKind.Line => BuildSegmentPoints(start, end),
            ShapeKind.Arrow => BuildArrowPoints(start, end),
            ShapeKind.Rectangle => BuildRectanglePoints(start, end),
            ShapeKind.Ellipse => BuildEllipsePoints(start, end),
            ShapeKind.Triangle => BuildTrianglePoints(start, end),
            _ => BuildSegmentPoints(start, end)
        };
    }

    public static Stroke CreateStroke(
        ShapeKind kind,
        Point start,
        Point end,
        Color color,
        double thickness,
        bool constrain = false, Rect? pageBounds = null)
    {
        var points = BuildPoints(kind, start, end, constrain, pageBounds);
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
        ShapeKind.Ellipse => "Elip",
        ShapeKind.Triangle => "Tam giác",
        _ => "Hình"
    };

    private static Point ApplyConstraint(ShapeKind kind, Point start, Point end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;

        if (kind is ShapeKind.Rectangle or ShapeKind.Ellipse or ShapeKind.Triangle)
        {
            var aspect = kind == ShapeKind.Triangle ? Math.Sqrt(3) / 2 : 1.0;
            var side = Math.Max(Math.Abs(dx), Math.Abs(dy) / aspect);
            return new Point(
                start.X + (dx >= 0 ? side : -side),
                start.Y + (dy >= 0 ? side : -side) * aspect);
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
        var bounds = new Rect(start, end);
        return BuildPolygon(bounds.TopLeft, bounds.TopRight, bounds.BottomRight, bounds.BottomLeft);
    }

    private static List<Point> BuildTrianglePoints(Point start, Point end)
    {
        var bounds = new Rect(start, end);
        var apex = new Point((start.X + end.X) / 2, bounds.Top);
        return BuildPolygon(apex, bounds.BottomRight, bounds.BottomLeft);
    }

    private static List<Point> BuildPolygon(params Point[] vertices)
    {
        var points = new List<Point> { vertices[0] };
        for (var i = 0; i < vertices.Length; i++)
        {
            AppendSampledSegment(points, vertices[i], vertices[(i + 1) % vertices.Length], includeStart: false);
        }
        return points;
    }

    private static List<Point> BuildEllipsePoints(Point start, Point end)
    {
        var bounds = new Rect(start, end);
        var rx = bounds.Width / 2;
        var ry = bounds.Height / 2;
        if (rx == 0 || ry == 0)
        {
            return BuildSegmentPoints(start, end);
        }

        // Sample whole quadrants so the preview and ink both reach every edge.
        var quarterSteps = Math.Max(8, (int)Math.Ceiling(Math.PI / 2 * Math.Max(rx, ry) / 10));
        var steps = 4 * quarterSteps;
        var center = new Point(bounds.Left + rx, bounds.Top + ry);
        var points = new List<Point>(steps + 1);
        for (var i = 0; i < steps; i++)
        {
            var angle = Math.Tau * i / steps;
            points.Add(new Point(center.X + rx * Math.Cos(angle), center.Y + ry * Math.Sin(angle)));
        }
        points.Add(points[0]);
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
        for (var i = startIndex; i < steps; i++)
        {
            var t = (double)i / steps;
            output.Add(new Point(a.X + dx * t, a.Y + dy * t));
        }
        output.Add(b);
    }
}
