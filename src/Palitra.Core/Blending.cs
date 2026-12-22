namespace Palitra.Core;

public static class Blending
{
    /// <summary>Puts <paramref name="top"/> over <paramref name="bottom"/> in place.</summary>
    internal static void BlendRow(Span<Bgra> bottom, ReadOnlySpan<Bgra> top, BlendMode mode, byte opacity)
    {
        for (int i = 0; i < bottom.Length; i++)
            bottom[i] = Blend(bottom[i], top[i], mode, opacity);
    }

    /// <summary>One pixel of <paramref name="top"/> over <paramref name="bottom"/>, both straight alpha.</summary>
    public static Bgra Blend(Bgra bottom, Bgra top, BlendMode mode, byte opacity)
    {
        int topA = Div255(top.A * opacity);
        if (topA == 0) return bottom;
        if (bottom.A == 0) return top with { A = (byte)topA };

        // Weights are in units of 1/65025 so that rounding happens once.
        int both = topA * bottom.A;
        int topOnly = topA * (255 - bottom.A);
        int bottomOnly = (255 - topA) * bottom.A;
        int total = both + topOnly + bottomOnly;

        byte Channel(int d, int s) =>
            (byte)((topOnly * s + both * Mix(mode, d, s) + bottomOnly * d + total / 2) / total);

        return new Bgra(
            Channel(bottom.B, top.B),
            Channel(bottom.G, top.G),
            Channel(bottom.R, top.R),
            (byte)Div255(total));
    }

    private static int Div(int value, int divisor) => (value + divisor / 2) / divisor;

    private static int Div255(int value) => Div(value, 255);

    /// <summary>Combines one channel: <paramref name="d"/> is below, <paramref name="s"/> is above.</summary>
    private static int Mix(BlendMode mode, int d, int s) => mode switch
    {
        BlendMode.Multiply => Div255(d * s),
        BlendMode.Additive => Math.Min(255, d + s),
        BlendMode.ColorBurn => s == 0 ? 0 : Math.Max(0, 255 - Div((255 - d) * 255, s)),
        BlendMode.ColorDodge => s == 255 ? 255 : Math.Min(255, Div(d * 255, 255 - s)),
        BlendMode.Reflect => s == 255 ? 255 : Math.Min(255, Div(d * d, 255 - s)),
        BlendMode.Glow => d == 255 ? 255 : Math.Min(255, Div(s * s, 255 - d)),
        BlendMode.Overlay => d < 128 ? Div255(2 * d * s) : 255 - Div255(2 * (255 - d) * (255 - s)),
        BlendMode.Difference => Math.Abs(d - s),
        BlendMode.Negation => 255 - Math.Abs(255 - d - s),
        BlendMode.Lighten => Math.Max(d, s),
        BlendMode.Darken => Math.Min(d, s),
        BlendMode.Screen => 255 - Div255((255 - d) * (255 - s)),
        BlendMode.Xor => d ^ s,
        _ => s,
    };
}
