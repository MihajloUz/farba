using Palitra.Core;
using Palitra.Tools.Handles;

namespace Palitra.Tools.Moving;

/// <summary>Maps image pixels back into the original box.</summary>
internal readonly struct InverseMap
{
    private readonly double _cos, _sin, _scaleX, _scaleY, _centerX, _centerY, _halfW, _halfH;

    public InverseMap(RectI box, BoxTransform t)
    {
        (_cos, _sin) = (Math.Cos(t.Angle), Math.Sin(t.Angle));
        (_scaleX, _scaleY, _centerX, _centerY) = (t.ScaleX, t.ScaleY, t.CenterX, t.CenterY);
        (_halfW, _halfH) = (box.Width / 2.0, box.Height / 2.0);

        // The canvas-independent rectangle of pixels the box can reach.
        double w = box.Width * t.ScaleX / 2, h = box.Height * t.ScaleY / 2;
        double reachX = Math.Abs(w * _cos) + Math.Abs(h * _sin), reachY = Math.Abs(w * _sin) + Math.Abs(h * _cos);
        int left = Floor(t.CenterX - reachX), top = Floor(t.CenterY - reachY);
        Reach = new RectI(left, top, Ceiling(t.CenterX + reachX) - left, Ceiling(t.CenterY + reachY) - top);

        static int Floor(double v) => (int)Math.Clamp(Math.Floor(v + 1e-6), -1e9, 1e9);
        static int Ceiling(double v) => (int)Math.Clamp(Math.Ceiling(v - 1e-6), -1e9, 1e9);
    }

    public RectI Reach { get; }

    /// <summary>
    /// The position in the box, from its top left corner, that lands on the middle of
    /// image pixel (x, y).
    /// </summary>
    public (double U, double V) Source(int x, int y)
    {
        double dx = x + 0.5 - _centerX, dy = y + 0.5 - _centerY;
        return ((dx * _cos + dy * _sin) / _scaleX + _halfW, (dy * _cos - dx * _sin) / _scaleY + _halfH);
    }

    /// <summary>How much of the pixel the box covers, smoothing its edges over one image pixel.</summary>
    public float EdgeCoverage(double u, double v)
    {
        double x = Math.Min(u, _halfW * 2 - u) * Math.Abs(_scaleX) + 0.5;
        double y = Math.Min(v, _halfH * 2 - v) * Math.Abs(_scaleY) + 0.5;
        return (float)(Math.Clamp(x, 0, 1) * Math.Clamp(y, 0, 1));
    }
}

/// <summary>Reads between the pixels of the original box, repeating its edge pixels outside it.</summary>
internal static class Sampler
{
    /// <summary>Receives the pixels that make up one sample. A struct, so calls are not virtual.</summary>
    public interface ISink
    {
        void Add(int x, int y, float weight);
    }

    public static void Visit<T>(double u, double v, int width, int height, Resampling mode, ref T sink)
        where T : struct, ISink
    {
        if (mode == Resampling.Nearest)
        {
            sink.Add(Math.Clamp((int)Math.Floor(u), 0, width - 1), Math.Clamp((int)Math.Floor(v), 0, height - 1), 1);
            return;
        }

        u -= 0.5;
        v -= 0.5;
        int x0 = (int)Math.Floor(u), y0 = (int)Math.Floor(v);
        int radius = mode == Resampling.Bicubic ? 2 : 1;
        for (int y = y0 - radius + 1; y <= y0 + radius; y++)
        {
            float wy = Weight(Math.Abs(v - y), mode);
            if (wy == 0) continue;
            for (int x = x0 - radius + 1; x <= x0 + radius; x++)
            {
                float w = wy * Weight(Math.Abs(u - x), mode);
                if (w != 0) sink.Add(Math.Clamp(x, 0, width - 1), Math.Clamp(y, 0, height - 1), w);
            }
        }
    }

    private static float Weight(double t, Resampling mode)
    {
        if (mode != Resampling.Bicubic) return (float)Math.Max(0, 1 - t);
        if (t < 1) return (float)((1.5 * t - 2.5) * t * t + 1);
        return t < 2 ? (float)(((-0.5 * t + 2.5) * t - 4) * t + 2) : 0;
    }
}
