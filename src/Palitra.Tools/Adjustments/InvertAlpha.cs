using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class InvertAlpha
{
    /// <summary>Swaps transparent for opaque.</summary>
    public static IAdjustment Create() => new SliderAdjustment("invert-alpha", "Invert alpha",
        [],
        (_, _) => ColorMath.PerPixel(p => p with { A = (byte)(255 - p.A) }));
}
