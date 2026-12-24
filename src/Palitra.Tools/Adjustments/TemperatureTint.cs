using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class TemperatureTint
{
    /// <summary>White balance by channel gains: warmer adds red and removes blue, tint trades green for magenta.</summary>
    public static IAdjustment Create() => new SliderAdjustment("temperature-tint", "Temperature and tint",
        [
            new("temperature", "Temperature", -100, 100, 0, 1),
            new("tint", "Tint", -100, 100, 0, 1),
        ],
        (values, _) =>
        {
            double warm = 0.3 * values["temperature"] / 100, magenta = 0.3 * values["tint"] / 100;
            return ColorMath.Lookup(
                ColorMath.Table(v => v * (1 + warm)),
                ColorMath.Table(v => v * (1 - magenta)),
                ColorMath.Table(v => v * (1 - warm)));
        });
}
