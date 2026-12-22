using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class Sepia
{
    /// <summary>The widely published sepia color matrix, mixed with the original by intensity.</summary>
    public static IAdjustment Create() => new SliderAdjustment("sepia", "Sepia",
        [
            new("intensity", "Intensity", 0, 100, 100, 1),
        ],
        (values, _) =>
        {
            double amount = values["intensity"] / 100;
            return ColorMath.PerPixel(p =>
            {
                byte Tone(double r, double g, double b, byte original) =>
                    ColorMath.ToByte(original + amount * (Math.Min(255, r * p.R + g * p.G + b * p.B) - original));
                return new Bgra(
                    Tone(0.272, 0.534, 0.131, p.B), Tone(0.349, 0.686, 0.168, p.G), Tone(0.393, 0.769, 0.189, p.R), p.A);
            });
        });
}
