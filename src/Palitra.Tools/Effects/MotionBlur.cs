using System.Runtime.Intrinsics;
using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Averages each pixel with those along a straight line through it, as a camera moving in that
/// direction would. The angle is in degrees, clockwise from pointing right.
/// </summary>
internal sealed class MotionBlur : IEffect
{
    public string Id => "motion-blur";
    public string Name => "Motion blur";
    public string Menu => "Blurs";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
        [new("angle", "Angle", -180, 180, 0, 1), new("distance", "Distance", 0, 500, 10, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("angle", 0), new("distance", 10)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        var taps = Taps(values["angle"] * Math.PI / 180, values["distance"]);
        int right = source.Width - 1, bottom = source.Height - 1;

        render.For(area.Height, 1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            for (int x = 0; x < row.Length; x++)
            {
                int atX = area.X + x, atY = area.Y + y;
                if (taps.Length == 1)
                {
                    row[x] = source[atX, atY];
                    continue;
                }
                var sum = Vector128<float>.Zero;
                foreach (var (dx, dy, weight) in taps)
                    sum += Premultiplied.From(
                        source[Math.Clamp(atX + dx, 0, right), Math.Clamp(atY + dy, 0, bottom)]) * weight;
                row[x] = Premultiplied.ToPixel(sum);
            }
        });
    }

    /// <summary>
    /// The pixels to average and their weights, the same for every place: points one pixel apart
    /// along the line, each shared among the four pixels around it.
    /// </summary>
    private static (int X, int Y, float Weight)[] Taps(double angle, double distance)
    {
        int steps = (int)Math.Round(distance);
        var weights = new Dictionary<(int, int), double>();
        for (int i = 0; i <= steps; i++)
        {
            double t = i - steps / 2.0;
            // Rounded, so that right angles land on whole pixels.
            double x = Math.Round(t * Math.Cos(angle), 6), y = Math.Round(t * Math.Sin(angle), 6);
            int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
            double fx = x - left, fy = y - top;
            Add(left, top, (1 - fx) * (1 - fy));
            Add(left + 1, top, fx * (1 - fy));
            Add(left, top + 1, (1 - fx) * fy);
            Add(left + 1, top + 1, fx * fy);
        }
        // Row by row, so that memory is read in order.
        return [.. weights.OrderBy(w => w.Key.Item2).ThenBy(w => w.Key.Item1)
            .Select(w => (w.Key.Item1, w.Key.Item2, (float)(w.Value / (steps + 1))))];

        void Add(int x, int y, double weight)
        {
            if (weight > 0) weights[(x, y)] = weights.GetValueOrDefault((x, y)) + weight;
        }
    }
}
