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
            double turn = values["hue"], saturation = values["saturation"] / 100, lightness = values["lightness"] / 100;
            // Going through HSL and back could change a value by rounding.
            if (turn == 0 && saturation == 1 && lightness == 0) return ColorMath.PerPixel(p => p);
            return ColorMath.PerPixel(p => Adjust(p, turn, saturation, lightness));
        });

    private static Bgra Adjust(Bgra p, double turn, double saturation, double lightness)
    {
        double r = p.R / 255.0, g = p.G / 255.0, b = p.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double chroma = max - min, l = (max + min) / 2;
        double s = chroma == 0 ? 0 : chroma / (1 - Math.Abs(2 * l - 1));
        // Hue in sixths of the color circle.
        double h = chroma == 0 ? 0
            : max == r ? (g - b) / chroma
            : max == g ? (b - r) / chroma + 2
            : (r - g) / chroma + 4;

        h = ((h + turn / 60) % 6 + 6) % 6;
        s = Math.Min(1, s * saturation);
        l = lightness > 0 ? l + (1 - l) * lightness : l * (1 + lightness);

        double c = (1 - Math.Abs(2 * l - 1)) * s;
        double x = c * (1 - Math.Abs(h % 2 - 1));
        (r, g, b) = (int)h switch
        {
            0 => (c, x, 0.0),
            1 => (x, c, 0.0),
            2 => (0.0, c, x),
            3 => (0.0, x, c),
            4 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        double low = l - c / 2;
        // The small addition keeps exact halves from rounding down through float error.
        byte Byte(double value) => ColorMath.ToByte((value + low) * 255 + 1e-9);
        return new Bgra(Byte(b), Byte(g), Byte(r), p.A);
    }
}
