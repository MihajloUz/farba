using System.Buffers;
using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Paints the area a round tip passes over between two points. Coverage comes from the
/// distance to the line segment, so fast pointer movement leaves no gaps.
/// </summary>
internal static class RoundTip
{
    private const int BandHeight = 64;

    public static void Sweep(
        IEditTransaction edit, StrokeBuffer buffer, ToolContext context,
        double x0, double y0, double x1, double y1)
    {
        double radius = Math.Max(context.BrushSize, 1) / 2;
        // A smaller hard tip could pass between pixel centers and leave holes.
        if (!context.Antialias) radius = Math.Max(radius, 0.7072);
        double hardness = Math.Clamp(context.Hardness, 0, 1);
        double outer = context.Antialias ? radius + 0.5 : radius;
        double inner = radius * hardness;
        if (context.Antialias) inner = Math.Max(0, Math.Min(inner, radius - 0.5));

        int width = edit.Target.Width, height = edit.Target.Height;
        int top = Math.Max(0, (int)Math.Floor(Math.Min(y0, y1) - outer));
        int bottom = Math.Min(height - 1, (int)Math.Ceiling(Math.Max(y0, y1) + outer));
        if (top > bottom) return;

        double dx = x1 - x0, dy = y1 - y0, lengthSquared = dx * dx + dy * dy;
        byte[] scratch = ArrayPool<byte>.Shared.Rent(width);
        Span<(int Left, int Right)> spans = stackalloc (int, int)[BandHeight];

        for (int bandTop = top; bandTop <= bottom;)
        {
            int bandEnd = Math.Min(bottom + 1, (bandTop / BandHeight + 1) * BandHeight);
            int left = width, right = 0;
            for (int y = bandTop; y < bandEnd; y++)
            {
                var span = RowSpan(y + 0.5, outer, x0, y0, dx, dy, width);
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
                    double py = y + 0.5;
                    for (int x = from; x < to; x++)
                    {
                        double px = x + 0.5;
                        double t = lengthSquared == 0
                            ? 0
                            : Math.Clamp(((px - x0) * dx + (py - y0) * dy) / lengthSquared, 0, 1);
                        double ex = px - x0 - t * dx, ey = py - y0 - t * dy;
                        double squared = ex * ex + ey * ey;
                        scratch[x - from] =
                            squared > outer * outer ? (byte)0 :
                            squared <= inner * inner ? (byte)255 :
                            outer == inner ? (byte)255 :
                            Falloff(Math.Sqrt(squared), inner, outer, context.Antialias);
                    }
                    buffer.PaintRow(from, y, scratch.AsSpan(0, to - from));
                }
            }
            bandTop = bandEnd;
        }
        ArrayPool<byte>.Shared.Return(scratch);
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
