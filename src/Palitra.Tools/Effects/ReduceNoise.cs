using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// A bilateral filter: each pixel is averaged with its neighbors, those of a different color
/// counting for little, so grain smooths out and edges stay.
/// </summary>
internal sealed class ReduceNoise : IEffect
{
    public string Id => "reduce-noise";
    public string Name => "Reduce noise";
    public string Menu => "Noise";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
        [new("radius", "Radius", 1, 10, 3, 1), new("strength", "Strength", 0, 100, 30, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("radius", 3), new("strength", 30)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        int radius = (int)Math.Round(values["radius"]);
        double strength = values["strength"];

        // Weight by distance, and by the largest difference among the channels.
        int width = 2 * radius + 1;
        var near = new float[width * width];
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
                near[(dy + radius) * width + dx + radius] =
                    (float)Math.Exp(-2.0 * (dx * dx + dy * dy) / (radius * radius));
        var alike = new float[256];
        double tolerance = Math.Max(strength * 0.8, 1e-9);
        for (int d = 0; d < 256; d++) alike[d] = (float)Math.Exp(-0.5 * d * d / (tolerance * tolerance));

        int right = source.Width - 1, bottom = source.Height - 1;
        render.For(area.Height, 1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            int atY = area.Y + y;
            for (int x = 0; x < row.Length; x++)
            {
                int atX = area.X + x;
                var center = source[atX, atY];
                if (center.A == 0 || strength == 0)
                {
                    row[x] = center;
                    continue;
                }
                float blue = 0, green = 0, red = 0, alpha = 0, colors = 0, total = 0;
                for (int dy = -radius, at = 0; dy <= radius; dy++)
                {
                    var line = source.Row(Math.Clamp(atY + dy, 0, bottom));
                    for (int dx = -radius; dx <= radius; dx++, at++)
                    {
                        var p = line[Math.Clamp(atX + dx, 0, right)];
                        // A transparent pixel has no color to compare, only its alpha.
                        int difference = Math.Abs(p.A - center.A);
                        if (p.A != 0)
                            difference = Math.Max(difference, Math.Max(
                                Math.Abs(p.B - center.B),
                                Math.Max(Math.Abs(p.G - center.G), Math.Abs(p.R - center.R))));
                        float weight = near[at] * alike[difference];
                        float colored = weight * p.A;
                        blue += p.B * colored;
                        green += p.G * colored;
                        red += p.R * colored;
                        colors += colored;
                        alpha += p.A * weight;
                        total += weight;
                    }
                }
                row[x] = new Bgra(
                    (byte)(blue / colors + 0.5f), (byte)(green / colors + 0.5f),
                    (byte)(red / colors + 0.5f), (byte)(alpha / total + 0.5f));
            }
        });
    }
}
