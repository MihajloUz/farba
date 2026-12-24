using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class Exposure
{
    /// <summary>Doubles or halves the light per stop, in linear light.</summary>
    public static IAdjustment Create() => new SliderAdjustment("exposure", "Exposure",
        [
            new("exposure", "Exposure (stops)", -3, 3, 0, 0.1),
        ],
        (values, _) =>
        {
            double gain = Math.Pow(2, values["exposure"]);
            // The sRGB transfer functions.
            static double ToLinear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            static double ToStored(double v) => v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return ColorMath.Lookup(ColorMath.Table(v => 255 * ToStored(Math.Min(1, ToLinear(v / 255.0) * gain))));
        });
}
