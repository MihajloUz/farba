using Palitra.Core;

namespace Palitra.Tools.Drawing;

internal static class PixelMath
{
    /// <summary>Normal "over" blend of a color at the given strength (0 to 1), straight alpha.</summary>
    public static Bgra Over(Bgra under, Bgra color, float strength)
    {
        float sa = color.A / 255f * strength;
        if (sa <= 0) return under;
        float da = under.A / 255f * (1 - sa);
        float a = sa + da;
        return new Bgra(
            Round((color.B * sa + under.B * da) / a),
            Round((color.G * sa + under.G * da) / a),
            Round((color.R * sa + under.R * da) / a),
            Round(a * 255));
    }

    /// <summary>Moves a pixel toward a color, alpha included. Used by Overwrite.</summary>
    public static Bgra Mix(Bgra under, Bgra color, float strength)
    {
        if (strength >= 1) return color;
        if (strength <= 0) return under;
        float from = under.A * (1 - strength), to = color.A * strength;
        float a = from + to;
        if (a <= 0) return default;
        return new Bgra(
            Round((under.B * from + color.B * to) / a),
            Round((under.G * from + color.G * to) / a),
            Round((under.R * from + color.R * to) / a),
            Round(a));
    }

    public static byte Round(float value) => (byte)Math.Clamp(value + 0.5f, 0, 255);
}
