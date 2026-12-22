using Palitra.Core;

namespace Palitra.App;

internal static class Thumbnails
{
    /// <summary>
    /// Scales down by averaging the area behind each pixel, so that thin lines stay visible.
    /// Large pictures are read every few pixels, never further apart than 4, which keeps it
    /// quick and still meets every line at least 4 pixels wide.
    /// </summary>
    public static Surface Shrink(Surface source, int width, int height)
    {
        var small = new Surface(width, height);
        var step = Math.Clamp(Math.Min(source.Width / width, source.Height / height) / 16, 1, 4);
        for (var y = 0; y < height; y++)
        {
            int top = (int)((long)y * source.Height / height);
            int bottom = Math.Max(top + 1, (int)((long)(y + 1) * source.Height / height));
            for (var x = 0; x < width; x++)
            {
                int left = (int)((long)x * source.Width / width);
                int right = Math.Max(left + 1, (int)((long)(x + 1) * source.Width / width));
                long b = 0, g = 0, r = 0, a = 0, count = 0;
                for (var sy = top; sy < bottom; sy += step)
                {
                    var row = source.Row(sy);
                    for (var sx = left; sx < right; sx += step, count++)
                    {
                        // Colors count by their alpha, so transparent pixels do not darken the result.
                        var p = row[sx];
                        b += p.B * p.A;
                        g += p.G * p.A;
                        r += p.R * p.A;
                        a += p.A;
                    }
                }
                if (a > 0)
                    small[x, y] = new Bgra((byte)((b + a / 2) / a), (byte)((g + a / 2) / a),
                        (byte)((r + a / 2) / a), (byte)((a + count / 2) / count));
            }
        }
        return small;
    }
}
