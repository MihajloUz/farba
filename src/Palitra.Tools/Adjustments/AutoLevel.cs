using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class AutoLevel
{
    /// <summary>Stretches each channel so its darkest value becomes 0 and its brightest 255.</summary>
    public static IAdjustment Create() => new SliderAdjustment("auto-level", "Auto-level",
        [],
        (_, histogram) => ColorMath.Lookup(
            Stretch(histogram.Red), Stretch(histogram.Green), Stretch(histogram.Blue)));

    private static byte[] Stretch(int[] counts)
    {
        int low = Array.FindIndex(counts, n => n > 0), high = Array.FindLastIndex(counts, n => n > 0);
        // A single value, or nothing to measure, leaves the channel as it is.
        return high <= low
            ? ColorMath.Table(v => v)
            : ColorMath.Table(v => (v - low) * 255.0 / (high - low));
    }
}
