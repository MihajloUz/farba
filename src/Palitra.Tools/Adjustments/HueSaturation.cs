using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class HueSaturation
{
    /// <summary>Turns hue and scales saturation in HSL, then moves toward white or black.</summary>
    public static IAdjustment Create() => new SliderAdjustment("hue-saturation", "Hue and saturation",
        [
            new("hue", "Hue", -180, 180, 0, 1),
            new("saturation", "Saturation", 0, 200, 100, 1),
            new("lightness", "Lightness", -100, 100, 0, 1),
        ],
        (values, _) =>
        {
            float turn = (float)values["hue"] / 30;
            float saturation = (float)values["saturation"] / 100, lightness = (float)values["lightness"] / 100;
            // Going through HSL and back could change a value by rounding.
            if (turn == 0 && saturation == 1 && lightness == 0) return ColorMath.PerPixel(p => p);
            // A loop over the row, because a call per pixel is too slow for a live preview.
            return (source, result) =>
            {
                for (int i = 0; i < source.Length; i++) result[i] = Adjust(source[i], turn, saturation, lightness);
            };
        });

    /// <summary>Hue is counted in twelfths of the color circle.</summary>
    private static Bgra Adjust(Bgra p, float turn, float saturation, float lightness)
    {
        int max = Math.Max(p.R, Math.Max(p.G, p.B)), min = Math.Min(p.R, Math.Min(p.G, p.B));
        int chroma = max - min, sum = max + min;
        float l = sum / 510f;
        float s = 0, h = 0;
        if (chroma != 0)
        {
            s = Math.Min(1, chroma / (float)(255 - Math.Abs(sum - 255)) * saturation);
            float step = 2f / chroma;
            h = max == p.R ? (p.G - p.B) * step
                : max == p.G ? (p.B - p.R) * step + 4
                : (p.R - p.G) * step + 8;
        }
        h += turn;
        l = lightness > 0 ? l + (1 - l) * lightness : l * (1 + lightness);

        // The HSL to RGB formula of the CSS color specification.
        float spread = s * Math.Min(l, 1 - l);
        return new Bgra(Channel(h + 4, l, spread), Channel(h + 8, l, spread), Channel(h, l, spread), p.A);
    }

    private static byte Channel(float k, float l, float spread)
    {
        // From -2 to 26, so two steps bring it into 0 to 12 without a slow remainder.
        if (k < 0) k += 12;
        if (k >= 12) k -= 12;
        if (k >= 12) k -= 12;
        float value = l - spread * Math.Clamp(Math.Min(k - 3, 9 - k), -1, 1);
        // The small addition keeps exact halves from rounding down through float error.
        return (byte)(value * 255 + 0.5001f);
    }
}
