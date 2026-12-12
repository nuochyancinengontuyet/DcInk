namespace DcInk;

/// <summary>Positions in device-independent pixels. Ink stays in unscaled page coordinates.</summary>
internal readonly record struct PageLayout(double SheetWidth, double SheetHeight, double ViewHeight,
    int Count, bool Continuous)
{
    public const double Margin = 16;
    public const double Gap = 36;
    public const double EndSpace = 42;
    public double Step => SheetHeight + Gap;
    public double Top => Math.Max(Margin, (ViewHeight - SheetHeight - (Continuous ? EndSpace : 0)) / 2);
    public double Width => SheetWidth + 2 * Margin;
    public double Height => 2 * Top + SheetHeight + (Continuous ? (Count - 1) * Step + EndSpace : 0);
    public double PageTop(int index) => Top + (Continuous ? Step * index : 0);
    public double Start(int index) => Continuous ? Step * index : 0;
    public int Nearest(double y) =>
        Math.Clamp((int)Math.Floor((y - Top + Gap / 2) / Step), 0, Count - 1);

    public (int First, int Last) VisibleRange(double offset)
    {
        // Keep a neighboring sheet ready for an uninterrupted stroke after scrolling.
        return (Math.Max(0, Nearest(offset) - 1), Math.Min(Count - 1, Nearest(offset + ViewHeight) + 1));
    }

    public double Remap(double y, PageLayout next)
    {
        int index = Nearest(y);
        var within = (y - PageTop(index)) / SheetHeight;
        return next.PageTop(index) + within * next.SheetHeight;
    }
}

/// <summary>Only explicit movement beyond the end can append. A long wheel fling counts once.</summary>
internal sealed class AppendGesture
{
    public const double Threshold = 64;
    private const long QuietMs = 650;
    private long _lastWheel;
    private double _distance;
    private bool _latched;

    public bool Wheel(double delta, bool atEnd, long now)
    {
        if (now - _lastWheel >= QuietMs || delta < 0)
        {
            _latched = false;
            _distance = 0;
        }

        _lastWheel = now;
        if (!atEnd || delta <= 0 || _latched)
        {
            _distance = 0;
            return false;
        }

        _distance += delta;
        if (_distance < Threshold) return false;
        Hold(now);
        return true;
    }

    public void Hold(long now)
    {
        _latched = true;
        _lastWheel = now;
        _distance = 0;
    }
}
