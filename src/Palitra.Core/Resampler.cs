namespace Palitra.Core;

internal static class Resampler
{
    public static Surface Resize(Surface source, int width, int height, Resampling mode)
    {
        var result = new Surface(width, height);
        if (mode == Resampling.Nearest)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    result[x, y] = source[(int)((long)x * source.Width / width), (int)((long)y * source.Height / height)];
            return result;
        }

        // The buffer between the passes is new width by old height. When the other order
        // would be smaller, work on the transposed image.
        if ((long)width * source.Height > (long)height * source.Width)
            return Transpose(Resize(Transpose(source), height, width, mode));

        // Two filter passes, across then down. Shrinking widens the filter. Colors are weighted by
        // alpha so that invisible pixels do not tint their neighbours.
        var across = Weights(source.Width, width, mode);
        var down = Weights(source.Height, height, mode);
        var middle = new float[checked(width * source.Height * 4)];

        Parallel.For(0, source.Height, y =>
        {
            var row = source.Row(y);
            for (int x = 0; x < width; x++)
            {
                var (first, weights) = across[x];
                int o = (y * width + x) * 4;
                for (int i = 0; i < weights.Length; i++)
                {
                    var p = row[first + i];
                    float alpha = p.A * weights[i];
                    middle[o] += p.B * alpha;
                    middle[o + 1] += p.G * alpha;
                    middle[o + 2] += p.R * alpha;
                    middle[o + 3] += alpha;
                }
            }
        });

        Parallel.For(0, height, y =>
        {
            var (first, weights) = down[y];
            var row = result.Row(y);
            for (int x = 0; x < width; x++)
            {
                float b = 0, g = 0, r = 0, a = 0;
                for (int i = 0; i < weights.Length; i++)
                {
                    int o = ((first + i) * width + x) * 4;
                    b += middle[o] * weights[i];
                    g += middle[o + 1] * weights[i];
                    r += middle[o + 2] * weights[i];
                    a += middle[o + 3] * weights[i];
                }
                if (a >= 0.5f) row[x] = new Bgra(Byte(b / a), Byte(g / a), Byte(r / a), Byte(a));
            }
        });

        return result;
    }

    private static Surface Transpose(Surface source)
    {
        var result = new Surface(source.Height, source.Width);
        for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
                result[y, x] = source[x, y];
        return result;
    }

    private static byte Byte(float value) => (byte)Math.Clamp(value + 0.5f, 0, 255);

    /// <summary>For each output position, the first input position and the weights from there.</summary>
    private static (int First, float[] Weights)[] Weights(int from, int to, Resampling mode)
    {
        double scale = (double)from / to;
        double stretch = Math.Max(1, scale);
        double radius = stretch * (mode == Resampling.Bicubic ? 2 : 1);
        var all = new (int, float[])[to];
        for (int i = 0; i < to; i++)
        {
            double centre = (i + 0.5) * scale - 0.5;
            int first = Math.Max(0, (int)Math.Floor(centre - radius) + 1);
            int last = Math.Min(from - 1, (int)Math.Ceiling(centre + radius) - 1);
            var weights = new float[last - first + 1];
            double total = 0;
            for (int j = first; j <= last; j++)
                total += weights[j - first] = (float)Kernel(Math.Abs(j - centre) / stretch, mode);
            for (int j = 0; j < weights.Length; j++) weights[j] = (float)(weights[j] / total);
            all[i] = (first, weights);
        }
        return all;
    }

    /// <summary>Triangle for bilinear, Catmull-Rom for bicubic.</summary>
    private static double Kernel(double t, Resampling mode)
    {
        if (mode != Resampling.Bicubic) return Math.Max(0, 1 - t);
        if (t < 1) return (1.5 * t - 2.5) * t * t + 1;
        return t < 2 ? ((-0.5 * t + 2.5) * t - 4) * t + 2 : 0;
    }
}
