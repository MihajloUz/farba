using System.Runtime.InteropServices;
using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>Finds the pixels that match the one at a seed point.</summary>
internal static class FloodFill
{
    private const byte Match = 1, Reached = 2;

    /// <summary>
    /// Writes one byte per pixel into <paramref name="mask"/>, row by row. Only the returned
    /// bounds are meaningful; there, a pixel is filled when its byte equals the returned value.
    /// </summary>
    public static (RectI Bounds, byte Filled) Find(
        Surface source, Selection? selection, int seedX, int seedY,
        int tolerance, ToleranceAlpha alpha, FloodMode mode, byte[] mask)
    {
        int width = source.Width, height = source.Height;
        // No selection given, or an empty one: the whole surface is open.
        if (selection is { IsEmpty: true }) selection = null;
        var area = selection?.Bounds ?? new RectI(0, 0, width, height);
        if (area.Intersect(new RectI(seedX, seedY, 1, 1)).IsEmpty || (selection is not null && selection.Coverage(seedX, seedY) == 0))
            return default;

        MarkMatches(source, selection, area, source[seedX, seedY], tolerance, alpha, mask);
        if (mode == FloodMode.Global) return (BoundsOf(mask, width, area, Match), Match);
        return (Spread(mask, width, area, seedX, seedY), Reached);
    }

    /// <summary>Compares every pixel with the seed, rows in parallel.</summary>
    private static void MarkMatches(
        Surface source, Selection? selection, RectI area, Bgra seed,
        int tolerance, ToleranceAlpha alpha, byte[] mask)
    {
        // Tolerance is a percentage of the full channel range. Premultiplied comparison makes
        // fully transparent pixels match each other; straight compares the stored values.
        // Both sides are scaled by 255.
        int limit = Math.Clamp(tolerance, 0, 100) * 255 * 255 / 100;
        bool straight = alpha == ToleranceAlpha.Straight;
        int seedWeight = straight ? 255 : seed.A;
        bool Matches(Bgra p)
        {
            int weight = straight ? 255 : p.A;
            return Math.Abs(p.A - seed.A) * 255 <= limit
                && Math.Abs(p.B * weight - seed.B * seedWeight) <= limit
                && Math.Abs(p.G * weight - seed.G * seedWeight) <= limit
                && Math.Abs(p.R * weight - seed.R * seedWeight) <= limit;
        }

        Parallel.For(area.Y, area.Y + area.Height, y =>
        {
            var pixels = source.Row(y).Slice(area.X, area.Width);
            var raw = MemoryMarshal.Cast<Bgra, uint>(pixels);
            var row = mask.AsSpan(y * source.Width + area.X, area.Width);
            for (int x = 0; x < raw.Length;)
            {
                // Runs of one color are compared once.
                int run = 1;
                if (x + 1 < raw.Length && raw[x + 1] == raw[x])
                {
                    run = raw[x..].IndexOfAnyExcept(raw[x]);
                    if (run < 0) run = raw.Length - x;
                }
                row.Slice(x, run).Fill(Matches(pixels[x]) ? Match : (byte)0);
                x += run;
            }
            if (selection is null) return;
            for (int x = 0; x < row.Length; x++)
                if (selection.Coverage(area.X + x, y) == 0)
                    row[x] = 0;
        });
    }

    /// <summary>Turns the matches connected to the seed into <see cref="Reached"/>.</summary>
    private static RectI Spread(byte[] mask, int width, RectI area, int seedX, int seedY)
    {
        int left = int.MaxValue, top = int.MaxValue, right = 0, bottom = 0;
        var pending = new Stack<(int X, int Y)>();
        pending.Push((seedX, seedY));
        while (pending.TryPop(out var at))
        {
            var (x, y) = at;
            var row = mask.AsSpan(y * width + area.X, area.Width);
            int local = x - area.X;
            if (row[local] != Match) continue;

            int from = row[..local].LastIndexOfAnyExcept(Match) + 1;
            int to = row[local..].IndexOfAnyExcept(Match);
            to = to < 0 ? row.Length : local + to;
            row[from..to].Fill(Reached);

            left = Math.Min(left, area.X + from);
            right = Math.Max(right, area.X + to);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y + 1);

            // Queue the first pixel of each run of matches above and below.
            for (int next = y - 1; next <= y + 1; next += 2)
            {
                if (next < area.Y || next >= area.Y + area.Height) continue;
                var other = mask.AsSpan(next * width + area.X + from, to - from);
                for (int i = 0; i < other.Length;)
                {
                    int start = other[i..].IndexOf(Match);
                    if (start < 0) break;
                    i += start;
                    pending.Push((area.X + from + i, next));
                    int length = other[i..].IndexOfAnyExcept(Match);
                    if (length < 0) break;
                    i += length;
                }
            }
        }
        return right > 0 ? new RectI(left, top, right - left, bottom - top) : default;
    }

    private static RectI BoundsOf(byte[] mask, int width, RectI area, byte value)
    {
        int left = int.MaxValue, top = int.MaxValue, right = 0, bottom = 0;
        for (int y = area.Y; y < area.Y + area.Height; y++)
        {
            var row = mask.AsSpan(y * width + area.X, area.Width);
            int first = row.IndexOf(value);
            if (first < 0) continue;
            left = Math.Min(left, area.X + first);
            right = Math.Max(right, area.X + row.LastIndexOf(value) + 1);
            top = Math.Min(top, y);
            bottom = y + 1;
        }
        return right > 0 ? new RectI(left, top, right - left, bottom - top) : default;
    }
}
