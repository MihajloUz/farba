using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Draws a line in the chosen color around what is at least half opaque, outside of it and
/// under the layer. Distances are exact, so corners come out round.
/// </summary>
internal sealed class Outline : IEffect
{
    public string Id => "outline";
    public string Name => "Outline";
    public string Menu => "Stylize";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } = [new("width", "Width", 1, 100, 3, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("width", 3)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        var color = render.Color;
        double width = values["width"];
        // Anything farther than this from the area cannot reach it.
        int reach = (int)Math.Ceiling(width) + 1;
        int left = Math.Max(0, area.X - reach), right = Math.Min(source.Width, area.X + area.Width + reach);
        int top = Math.Max(0, area.Y - reach), bottom = Math.Min(source.Height, area.Y + area.Height + reach);
        int columns = right - left;

        // First down each column: how far the nearest solid pixel above or below is.
        var vertical = new int[columns * area.Height];
        render.For(columns, 0.4, () => new int[bottom - top], (x, down) =>
        {
            for (int i = 0, gap = reach; i < down.Length; i++)
                down[i] = gap = source[left + x, top + i].A >= 128 ? 0 : Math.Min(gap + 1, reach);
            for (int i = down.Length - 1, gap = reach; i >= 0; i--)
                down[i] = gap = Math.Min(down[i], down[i] == 0 ? 0 : Math.Min(gap + 1, reach));
            for (int y = 0; y < area.Height; y++) vertical[y * columns + x] = down[area.Y - top + y];
        });

        // Then along each row, over the columns near enough to matter.
        render.For(area.Height, 0.6, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            var original = source.Row(area.Y + y).Slice(area.X, area.Width);
            var distances = vertical.AsSpan(y * columns, columns);
            for (int x = 0; x < row.Length; x++)
            {
                var p = original[x];
                if (p.A == 255)
                {
                    row[x] = p;
                    continue;
                }
                int here = area.X - left + x, best = reach * reach;
                // Outwards from the pixel, until columns are farther than the best found.
                for (int step = 0; step * step < best; step++)
                {
                    if (here - step >= 0)
                        best = Math.Min(best, step * step + distances[here - step] * distances[here - step]);
                    if (here + step < columns)
                        best = Math.Min(best, step * step + distances[here + step] * distances[here + step]);
                }
                double cover = Math.Clamp(width + 1 - Math.Sqrt(best), 0, 1);
                var line = cover == 0 ? default : color with { A = (byte)(color.A * cover + 0.5) };
                row[x] = line.A == 0 ? p : Layers.Over(p, line);
            }
        });
    }
}
