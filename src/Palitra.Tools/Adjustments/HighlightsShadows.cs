using Palitra.Core;

namespace Palitra.Tools.Adjustments;

internal static class HighlightsShadows
{
    /// <summary>Lifts or lowers mostly the bright or mostly the dark tones.</summary>
    public static IAdjustment Create() => new SliderAdjustment("highlights-shadows", "Highlights and shadows",
        [
            new("highlights", "Highlights", -100, 100, 0, 1),
            new("shadows", "Shadows", -100, 100, 0, 1),
        ],
        (values, _) =>
        {
            double highlights = values["highlights"] / 100, shadows = values["shadows"] / 100;
            // The change in brightness for every brightness. Black and white stay put.
            var shift = new int[256];
            for (int v = 0; v < 256; v++)
            {
                double y = v / 255.0;
                double to = y + shadows * y * (1 - y) * (1 - y) + highlights * y * y * (1 - y);
                shift[v] = ColorMath.ToByte(to * 255) - v;
            }
            return ColorMath.PerPixel(p =>
            {
                int by = shift[ColorMath.Luma(p)];
                return new Bgra(
                    (byte)Math.Clamp(p.B + by, 0, 255),
                    (byte)Math.Clamp(p.G + by, 0, 255),
                    (byte)Math.Clamp(p.R + by, 0, 255),
                    p.A);
            });
        });
}
