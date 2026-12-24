using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Squares of one color, each the average of what it covers. The grid starts at the top left
/// corner of the picture, so it does not move with the selection.
/// </summary>
internal sealed class Pixelate : IEffect
{
    public string Id => "pixelate";
    public string Name => "Pixelate";
    public string Menu => "Stylize";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } = [new("size", "Cell size", 1, 200, 10, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("size", 10)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        int size = (int)Math.Round(values["size"]);
        // One row of cells at a time, only those the area touches.
        int firstColumn = area.X / size, lastColumn = (area.X + area.Width - 1) / size;
        int firstRow = area.Y / size, lastRow = (area.Y + area.Height - 1) / size;

        render.For(lastRow - firstRow + 1, 1, () => 0, (index, _) =>
        {
            int top = (firstRow + index) * size, bottom = Math.Min(top + size, source.Height);
            var colors = new Bgra[lastColumn - firstColumn + 1];
            for (int cell = 0; cell < colors.Length; cell++)
            {
                int left = (firstColumn + cell) * size, right = Math.Min(left + size, source.Width);
                colors[cell] = Average(source, left, top, right, bottom);
            }

            for (int y = Math.Max(top, area.Y); y < Math.Min(bottom, area.Y + area.Height); y++)
            {
                var row = result.Row(y - area.Y);
                for (int x = 0; x < row.Length; x++) row[x] = colors[(area.X + x) / size - firstColumn];
            }
        });
    }

    private static Bgra Average(Surface source, int left, int top, int right, int bottom)
    {
        // A single pixel is kept as it is, hidden color included.
        if (right - left == 1 && bottom - top == 1) return source[left, top];
        long blue = 0, green = 0, red = 0, alpha = 0;
        for (int y = top; y < bottom; y++)
            foreach (var p in source.Row(y)[left..right])
            {
                blue += p.B * p.A;
                green += p.G * p.A;
                red += p.R * p.A;
                alpha += p.A;
            }
        if (alpha == 0) return default;
        int count = (right - left) * (bottom - top);
        return new Bgra(
            (byte)((blue + alpha / 2) / alpha), (byte)((green + alpha / 2) / alpha),
            (byte)((red + alpha / 2) / alpha), (byte)((alpha + count / 2) / count));
    }
}
