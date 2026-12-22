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

        // Rows are independent. Each worker keeps one buffer of coverage changes, so a span
        // costs the same however long it is, and one pass per row sums them up.
        Parallel.For(top, bottom, () => new float[right - left + 1], (y, _, changes) =>
        {
            Array.Clear(changes);
            bool any = false;
            for (int s = 0; s < samples; s++)
            {
                if (crossings[(y - top) * samples + s] is not { } row) continue;
                row.Sort();
                for (int i = 0; i + 1 < row.Count; i += 2)
                {
                    double from = Math.Clamp(row[i], left, right) - left;
                    double to = Math.Clamp(row[i + 1], left, right) - left;
                    if (!antialias) (from, to) = (Math.Ceiling(from - 0.5), Math.Ceiling(to - 0.5));
                    if (to <= from) continue;
                    AddSpan(changes, from, to, 1f / samples);
                    any = true;
                }
            }
            if (!any) return changes;

            float covered = 0;
            byte value = 0;
            bool marked = false;
            for (int x = left; x < right; x++)
            {
                // Coverage only moves at the ends of spans; between them the byte is reused.
                if (changes[x - left] != 0)
                {
                    covered += changes[x - left];
                    value = (byte)Math.Clamp(covered * 255 + 0.5f, 0, 255);
                }
                if (value == 0) continue;
                mask[x, y] = value;
                marked = true;
            }
            // Written once per row: a shared write per pixel would stall the other workers.
            if (marked) empty = false;
            return changes;
        }, _ => { });
        return (mask, empty);
    }

    /// <summary>Adds weight over [from, to) as differences between neighboring pixels.</summary>
    private static void AddSpan(float[] changes, double from, double to, float weight)
    {
        int first = (int)from, last = (int)to;
        float head = (float)(first + 1 - from) * weight, tail = (float)(to - last) * weight;
        changes[first] += head;
        if (first + 1 < changes.Length) changes[first + 1] += weight - head;
        // The same two steps downward where the span ends.
        float endHead = weight - tail;
        if (last < changes.Length) changes[last] -= endHead;
        if (last + 1 < changes.Length) changes[last + 1] -= weight - endHead;
    }
}
