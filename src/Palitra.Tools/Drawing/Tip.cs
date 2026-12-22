using System.Buffers;
using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Paints the area a round or square tip passes over between two points. Coverage comes from the
/// distance to the line segment, so fast pointer movement leaves no gaps.
/// </summary>
internal static class Tip
{
    private const int BandHeight = 64;

    /// <summary>Paints from one stroke point to the next, sized by pressure if that is on.</summary>
    public static void Stroke(
        IEditTransaction edit, StrokeBuffer buffer, ToolContext context, StrokePoint from, StrokePoint to) =>
        Sweep(edit, buffer, new Swept(context, from, to));

    /// <summary>The tip's width at a point, smaller under light pressure if that is on.</summary>
    public static double Size(ToolContext context, StrokePoint p) =>
        context.PressureChangesSize ? context.BrushSize * Math.Clamp(p.Pressure, 0, 1) : context.BrushSize;

    private static void Sweep(IEditTransaction edit, StrokeBuffer buffer, in Swept shape)
    {
        int width = edit.Target.Width, height = edit.Target.Height;
        double reach = shape.Reach;
        int top = Math.Max(0, (int)Math.Floor(Math.Min(shape.Y0, shape.Y0 + shape.Dy) - reach));
        int bottom = Math.Min(height - 1, (int)Math.Ceiling(Math.Max(shape.Y0, shape.Y0 + shape.Dy) + reach));
        if (top > bottom) return;

        byte[] scratch = ArrayPool<byte>.Shared.Rent(width);
        Span<(int Left, int Right)> spans = stackalloc (int, int)[BandHeight];

        for (int bandTop = top; bandTop <= bottom;)
        {
            int bandEnd = Math.Min(bottom + 1, (bandTop / BandHeight + 1) * BandHeight);
            int left = width, right = 0;
            for (int y = bandTop; y < bandEnd; y++)
            {
                var span = RowSpan(y + 0.5, reach, shape.X0, shape.Y0, shape.Dx, shape.Dy, width);
                spans[y - bandTop] = span;
                if (span.Left >= span.Right) continue;
                left = Math.Min(left, span.Left);
                right = Math.Max(right, span.Right);
            }
            if (left < right)
            {
                edit.Touch(new RectI(left, bandTop, right - left, bandEnd - bandTop));
                for (int y = bandTop; y < bandEnd; y++)
                {
                    var (from, to) = spans[y - bandTop];
                    if (from >= to) continue;
                    var row = scratch.AsSpan(0, to - from);
                    Fill(shape, from, y + 0.5, row);
                    buffer.PaintRow(from, y, row);
                }
            }
            bandTop = bandEnd;
        }
        ArrayPool<byte>.Shared.Return(scratch);
    }

    /// <summary>
    /// Coverage of one row. The fully covered pixels of a swept tip are one unbroken run, so
    /// only the edges are measured: the row is read from both ends until it turns solid.
    /// </summary>
    private static void Fill(in Swept shape, int from, double py, Span<byte> row)
    {
        int left = 0;
        while (left < row.Length && (row[left] = shape.Coverage(from + left + 0.5, py)) < 255) left++;
        if (left == row.Length) return;
        int right = row.Length - 1;
        while (right > left && (row[right] = shape.Coverage(from + right + 0.5, py)) < 255) right--;
        if (right > left) row[(left + 1)..right].Fill(255);
    }

    /// <summary>A round or square tip moved along a segment, its size changing evenly.</summary>
    private readonly struct Swept
    {
        public readonly double X0, Y0, Dx, Dy;
        private readonly double _r0, _r1, _lengthSquared, _hardness, _slope, _level;
        private readonly bool _square, _antialias;

        public Swept(ToolContext context, StrokePoint from, StrokePoint to)
        {
            _square = context.BrushTip == BrushTip.Square;
            _antialias = context.Antialias;
            _hardness = Math.Clamp(context.Hardness, 0, 1);
            (_r0, _r1) = (Radius(context, from), Radius(context, to));
            (X0, Y0, Dx, Dy) = (from.X, from.Y, to.X - from.X, to.Y - from.Y);
            _lengthSquared = Dx * Dx + Dy * Dy;

            if (_square || _r0 == _r1) return;
            // A round end wide enough to hold the other one is all there is.
            if (Math.Abs(_r0 - _r1) >= Math.Sqrt(_lengthSquared))
            {
                if (_r1 > _r0) (X0, Y0, _r0) = (to.X, to.Y, _r1);
                (_r1, Dx, Dy, _lengthSquared) = (_r0, 0, 0, 0);
                return;
            }
            // The side of a tapered tip leans by this much against the path.
            _slope = (_r0 - _r1) / Math.Sqrt(_lengthSquared);
            _level = Math.Sqrt(1 - _slope * _slope);
        }

        /// <summary>How far from the segment anything can be painted.</summary>
        public double Reach => Math.Max(_r0, _r1) + (_antialias ? 0.5 : 0);

        private static double Radius(ToolContext context, StrokePoint at)
        {
            double radius = Math.Max(Size(context, at), 1) / 2;
            // A smaller hard round tip could pass between pixel centers and leave holes.
            return !context.Antialias && context.BrushTip == BrushTip.Round
                ? Math.Max(radius, 0.7072)
                : radius;
        }

        public byte Coverage(double px, double py)
        {
            double a = px - X0, b = py - Y0, distance, radius = _r0;
            if (_square)
            {
                (distance, radius) = SquareDistance(a, b, Dx, Dy, _r0, _r1 - _r0);
            }
            else if (_r0 == _r1)
            {
                double t = _lengthSquared == 0 ? 0 : Math.Clamp((a * Dx + b * Dy) / _lengthSquared, 0, 1);
                double ex = a - t * Dx, ey = b - t * Dy;
                double squared = ex * ex + ey * ey;
                // Most pixels are clearly in or out, which needs no square root.
                double outside = _antialias ? radius + 0.5 : radius, within = Inner(radius);
                if (squared > outside * outside) return 0;
                if (squared <= within * within) return 255;
                distance = Math.Sqrt(squared);
            }
            else
            {
                double length = Math.Sqrt(_lengthSquared);
                double along = (a * Dx + b * Dy) / length, across = Math.Abs(a * Dy - b * Dx) / length;
                double position = along * _level - across * _slope;
                if (position < 0) distance = Math.Sqrt(a * a + b * b);
                else if (position > _level * length)
                {
                    radius = _r1;
                    distance = Math.Sqrt((a - Dx) * (a - Dx) + (b - Dy) * (b - Dy));
                }
                else
                {
                    radius = _r0 + (_r1 - _r0) * Math.Clamp(along / length, 0, 1);
                    distance = radius + across * _level + along * _slope - _r0;
                }
            }

            double outer = _antialias ? radius + 0.5 : radius, inner = Inner(radius);
            if (distance > outer) return 0;
            if (distance <= inner || outer == inner) return 255;
            return Falloff(distance, inner, outer, _antialias);
        }

        private double Inner(double radius) =>
            _antialias ? Math.Max(0, Math.Min(radius * _hardness, radius - 0.5)) : radius * _hardness;
    }

    /// <summary>
    /// For a square tip "distance" is the larger of the two axis offsets. Returns the distance
    /// and half-width where the pixel is deepest inside along the path. That lies at an end or
    /// where one of the offsets is zero or both are equal.
    /// </summary>
    private static (double Distance, double Radius) SquareDistance(
        double a, double b, double dx, double dy, double r0, double grow)
    {
        double best = double.MaxValue, distance = 0, radius = 0;

        void At(double t)
        {
            t = double.IsFinite(t) ? Math.Clamp(t, 0, 1) : 0;
            double d = Math.Max(Math.Abs(a - t * dx), Math.Abs(b - t * dy)), r = r0 + grow * t;
            if (d - r < best) (best, distance, radius) = (d - r, d, r);
        }

        At(0);
        At(1);
        At(a / dx);
        At(b / dy);
        At((a - b) / (dx - dy));
        At((a + b) / (dx + dy));
        return (distance, radius);
    }

    private static byte Falloff(double distance, double inner, double outer, bool antialias)
    {
        double value = (outer - distance) / (outer - inner) * 255;
        if (!antialias) value = Math.Max(value, 1); // hard tips still reach their rim
        return (byte)Math.Clamp(value + 0.5, 0, 255);
    }

    /// <summary>The columns in one pixel row that can be within reach of the segment.</summary>
    private static (int Left, int Right) RowSpan(
        double py, double reach, double x0, double y0, double dx, double dy, int width)
    {
        double from = 0, to = 1;
        if (dy != 0)
        {
            double a = (py - reach - y0) / dy, b = (py + reach - y0) / dy;
            from = Math.Max(0, Math.Min(a, b));
            to = Math.Min(1, Math.Max(a, b));
        }
        else if (Math.Abs(py - y0) > reach) return default;
        if (from > to) return default;

        double xa = x0 + from * dx, xb = x0 + to * dx;
        int left = (int)Math.Clamp(Math.Floor(Math.Min(xa, xb) - reach), 0, width);
        int right = (int)Math.Clamp(Math.Ceiling(Math.Max(xa, xb) + reach), 0, width);
        return (left, right);
    }
}
