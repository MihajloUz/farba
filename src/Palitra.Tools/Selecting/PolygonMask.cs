using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>Turns a closed polygon in image pixels into a selection mask (even-odd rule).</summary>
internal static class PolygonMask
{
    private const int SubRows = 4;

    /// <param name="antialias">
    /// Gives edge pixels partial coverage; otherwise a pixel is in when its center is.
    /// </param>
    public static (SelectionMask Mask, bool IsEmpty) Create(
        int width, int height, IReadOnlyList<(double X, double Y)> points, bool antialias)
    {
        var mask = new SelectionMask(width, height);
        bool empty = true;
        if (points.Count < 3) return (mask, empty);

        int top = (int)Math.Clamp(Math.Floor(points.Min(p => p.Y)), 0, height);
        int bottom = (int)Math.Clamp(Math.Ceiling(points.Max(p => p.Y)), 0, height);
        int left = (int)Math.Clamp(Math.Floor(points.Min(p => p.X)), 0, width);
        int right = (int)Math.Clamp(Math.Ceiling(points.Max(p => p.X)), 0, width);
        if (top >= bottom || left >= right) return (mask, empty);

        // Where each edge crosses each horizontal sample line.
        int samples = antialias ? SubRows : 1;
        var crossings = new List<double>?[(bottom - top) * samples];
        for (int i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Count];
            if (a.Y == b.Y) continue;
            if (a.Y > b.Y) (a, b) = (b, a);
            // Sample line n sits at top + (n + 0.5) / samples.
            int first = (int)Math.Clamp(Math.Ceiling((a.Y - top) * samples - 0.5), 0, crossings.Length);
            int end = (int)Math.Clamp(Math.Ceiling((b.Y - top) * samples - 0.5), 0, crossings.Length);
            for (int n = first; n < end; n++)
            {
                double y = top + (n + 0.5) / samples;
                (crossings[n] ??= []).Add(a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X));
            }
        }

        // Rows are independent, so they are filled in parallel with one buffer per worker.
        Parallel.For(top, bottom, () => new float[right - left], (y, _, covered) =>
        {
            Array.Clear(covered);
            for (int s = 0; s < samples; s++)
            {
                if (crossings[(y - top) * samples + s] is not { } row) continue;
                row.Sort();
                for (int i = 0; i + 1 < row.Count; i += 2)
                {
                    double from = Math.Clamp(row[i], left, right), to = Math.Clamp(row[i + 1], left, right);
                    if (antialias) AddSpan(covered, from - left, to - left, 1f / samples);
                    else
                        for (int x = (int)Math.Ceiling(from - 0.5); x < to - 0.5; x++)
                            covered[x - left] = 1;
                }
            }
            for (int x = left; x < right; x++)
            {
                byte value = (byte)Math.Min(255, covered[x - left] * 255 + 0.5f);
                if (value == 0) continue;
                mask[x, y] = value;
                empty = false; // only ever cleared, so workers cannot undo each other
            }
            return covered;
        }, _ => { });
        return (mask, empty);
    }

    private static void AddSpan(float[] covered, double from, double to, float weight)
    {
        for (int x = (int)from; x < covered.Length && x < to; x++)
            covered[x] += (float)(Math.Min(to, x + 1) - Math.Max(from, x)) * weight;
    }
}
