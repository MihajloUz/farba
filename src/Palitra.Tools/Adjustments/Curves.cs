using Palitra.Core;

namespace Palitra.Tools.Adjustments;

public sealed record CurvePoint(byte Input, byte Output);

public enum CurvesMode { Luminosity, Rgb }

/// <summary>Only the curve of <see cref="Mode"/> is used: the first, or the three colors.</summary>
public sealed record CurvesSettings(
    CurvesMode Mode,
    IReadOnlyList<CurvePoint> Luminosity,
    IReadOnlyList<CurvePoint> Red,
    IReadOnlyList<CurvePoint> Green,
    IReadOnlyList<CurvePoint> Blue) : AdjustmentParameters;

internal static class Curves
{
    private static readonly CurvePoint[] Straight = [new(0, 0), new(255, 255)];

    public static IAdjustment Create() => new TypedAdjustment<CurvesSettings>("curves", "Curves",
        new CurvesSettings(CurvesMode.Luminosity, Straight, Straight, Straight, Straight),
        settings =>
        {
            if (settings.Mode == CurvesMode.Rgb)
                return ColorMath.Lookup(Table(settings.Red), Table(settings.Green), Table(settings.Blue));

            var table = Table(settings.Luminosity);
            return ColorMath.PerPixel(p =>
            {
                int luma = ColorMath.Luma(p);
                int shift = table[luma] - luma;
                return new Bgra(
                    (byte)Math.Clamp(p.B + shift, 0, 255),
                    (byte)Math.Clamp(p.G + shift, 0, 255),
                    (byte)Math.Clamp(p.R + shift, 0, 255),
                    p.A);
            });
        });

    /// <summary>
    /// A smooth curve through the points that never overshoots them (Fritsch-Carlson
    /// monotone cubic). It is flat beyond the end points. Points may come in any order; of
    /// those with the same input the last counts. No points means no change.
    /// </summary>
    private static byte[] Table(IReadOnlyList<CurvePoint>? points)
    {
        var sorted = new SortedDictionary<int, int>();
        foreach (var point in points ?? [])
            if (point is not null) sorted[point.Input] = point.Output;

        if (sorted.Count == 0) return ColorMath.Table(v => v);
        int[] x = [.. sorted.Keys], y = [.. sorted.Values];
        int n = x.Length;
        if (n == 1) return ColorMath.Table(_ => y[0]);

        var slope = new double[n - 1];
        for (int i = 0; i < n - 1; i++) slope[i] = (double)(y[i + 1] - y[i]) / (x[i + 1] - x[i]);

        var tangent = new double[n];
        tangent[0] = slope[0];
        tangent[n - 1] = slope[n - 2];
        for (int i = 1; i < n - 1; i++)
            tangent[i] = slope[i - 1] * slope[i] <= 0 ? 0 : (slope[i - 1] + slope[i]) / 2;

        for (int i = 0; i < n - 1; i++)
        {
            if (slope[i] == 0)
            {
                tangent[i] = tangent[i + 1] = 0;
                continue;
            }
            double a = tangent[i] / slope[i], b = tangent[i + 1] / slope[i];
            double length = Math.Sqrt(a * a + b * b);
            if (length <= 3) continue;
            tangent[i] = 3 / length * a * slope[i];
            tangent[i + 1] = 3 / length * b * slope[i];
        }

        return ColorMath.Table(v =>
        {
            if (v <= x[0]) return y[0];
            if (v >= x[n - 1]) return y[n - 1];
            int i = 0;
            while (v > x[i + 1]) i++;
            double h = x[i + 1] - x[i], t = (v - x[i]) / h, t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * y[i] + (t3 - 2 * t2 + t) * h * tangent[i]
                + (-2 * t3 + 3 * t2) * y[i + 1] + (t3 - t2) * h * tangent[i + 1];
        });
    }
}
