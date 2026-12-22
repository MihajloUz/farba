using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>Finds the pixels that match the one at a seed point.</summary>
internal static class FloodFill
{
    /// <returns>One flag per pixel, row by row, and the rectangle around the set ones.</returns>
    public static (bool[] Mask, RectI Bounds) Find(
        Surface source, Func<int, int, byte> selection, int seedX, int seedY,
        int tolerance, FloodMode mode)
    {
        int width = source.Width, height = source.Height;
        var mask = new bool[width * height];
        if (seedX < 0 || seedY < 0 || seedX >= width || seedY >= height || selection(seedX, seedY) == 0)
            return (mask, default);

        var seed = source[seedX, seedY];
        // Tolerance is a percentage of the full channel range, compared premultiplied,
        // so fully transparent pixels match each other. Both sides are scaled by 255.
        int limit = Math.Clamp(tolerance, 0, 100) * 255 * 255 / 100;
        int left = width, top = height, right = 0, bottom = 0;

        bool Wanted(int x, int y)
        {
            if (mask[y * width + x] || selection(x, y) == 0) return false;
            var p = source[x, y];
            return Math.Abs(p.A - seed.A) * 255 <= limit
                && Math.Abs(p.B * p.A - seed.B * seed.A) <= limit
                && Math.Abs(p.G * p.A - seed.G * seed.A) <= limit
                && Math.Abs(p.R * p.A - seed.R * seed.A) <= limit;
        }

        void Take(int from, int to, int y) // [from, to) in row y
        {
            mask.AsSpan(y * width + from, to - from).Fill(true);
            left = Math.Min(left, from);
            right = Math.Max(right, to);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y + 1);
        }

        if (mode == FloodMode.Global)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (Wanted(x, y)) Take(x, x + 1, y);
        }
        else
        {
            var pending = new Stack<(int X, int Y)>();
            pending.Push((seedX, seedY));
            while (pending.TryPop(out var at))
            {
                var (x, y) = at;
                if (!Wanted(x, y)) continue;
                int from = x, to = x + 1;
                while (from > 0 && Wanted(from - 1, y)) from--;
                while (to < width && Wanted(to, y)) to++;
                Take(from, to, y);

                for (int next = y - 1; next <= y + 1; next += 2)
                {
                    if (next < 0 || next >= height) continue;
                    bool inRun = false;
                    for (int i = from; i < to; i++)
                    {
                        bool wanted = Wanted(i, next);
                        if (wanted && !inRun) pending.Push((i, next));
                        inRun = wanted;
                    }
                }
            }
        }

        return (mask, right > left ? new RectI(left, top, right - left, bottom - top) : default);
    }
}
