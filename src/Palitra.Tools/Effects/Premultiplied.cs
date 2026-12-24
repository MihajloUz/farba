using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using Palitra.Core;

namespace Palitra.Tools.Effects;

/// <summary>
/// Pixels as blue, green, red and alpha in floating point, with the colors multiplied by alpha,
/// which is the form they can be averaged in: a transparent pixel then adds no color.
/// </summary>
internal static class Premultiplied
{
    /// <summary>Alpha stays 0 to 255; colors become their share of it, also 0 to 255.</summary>
    public static Vector128<float> From(Bgra p)
    {
        float share = p.A / 255f;
        return Vector128.Create(p.B * share, p.G * share, p.R * share, p.A);
    }

    /// <summary>
    /// Between pixels, counting whole numbers as pixel centers. Beyond the edge the border
    /// pixel repeats.
    /// </summary>
    public static Vector128<float> At(Surface source, double x, double y)
    {
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
        float fx = (float)(x - left), fy = (float)(y - top);
        int x0 = Math.Clamp(left, 0, source.Width - 1), x1 = Math.Clamp(left + 1, 0, source.Width - 1);
        var upper = source.Row(Math.Clamp(top, 0, source.Height - 1));
        var lower = source.Row(Math.Clamp(top + 1, 0, source.Height - 1));
        var above = From(upper[x0]) * (1 - fx) + From(upper[x1]) * fx;
        var below = From(lower[x0]) * (1 - fx) + From(lower[x1]) * fx;
        return above * (1 - fy) + below * fy;
    }

    public static Bgra ToPixel(Vector128<float> v)
    {
        float alpha = v.GetElement(3);
        if (alpha < 0.5f) return default;
        var scale = Vector128.Create(255f / alpha).WithElement(3, 1f);
        var whole = Vector128.ConvertToInt32(
            Vector128.Min(v * scale + Vector128.Create(0.5f), Vector128.Create(255f))).AsUInt32();
        var words = Vector128.Narrow(whole, whole);
        return Unsafe.BitCast<uint, Bgra>(Vector128.Narrow(words, words).AsUInt32().ToScalar());
    }
}
