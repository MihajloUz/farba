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
