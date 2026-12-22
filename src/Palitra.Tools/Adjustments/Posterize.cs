using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class Posterize
{
    /// <summary>Rounds each channel to a small number of evenly spaced values.</summary>
    public static IAdjustment Create() => new SliderAdjustment("posterize", "Posterize",
        [
            new("red", "Red", 2, 64, 16, 1, "levels"),
            new("green", "Green", 2, 64, 16, 1, "levels"),
            new("blue", "Blue", 2, 64, 16, 1, "levels"),
        ],
        (values, _) =>
        {
            static byte[] Steps(double levels)
            {
                double step = 255 / (Math.Round(levels) - 1);
                return ColorMath.Table(v => Math.Floor(v / step + 0.5) * step);
            }
            return ColorMath.Lookup(Steps(values["red"]), Steps(values["green"]), Steps(values["blue"]));
        });
}
