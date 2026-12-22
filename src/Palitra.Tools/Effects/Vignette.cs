using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Darkens the picture towards its corners, along ellipses that follow its shape. Size says
/// where the darkening starts and softness over how far it grows, both as a percentage of
/// the way from the middle to a corner.
/// </summary>
internal sealed class Vignette : IEffect
{
    public string Id => "vignette";
    public string Name => "Vignette";
    public string Menu => "Photo";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
    [
        new("amount", "Amount", 0, 100, 60, 1),
        new("size", "Size", 0, 100, 50, 1),
        new("softness", "Softness", 0, 100, 50, 1),
    ];
    public AdjustmentParameters Defaults =>
        new SliderValues(Settings.Select(s => KeyValuePair.Create(s.Id, s.Default)));
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        double amount = values["amount"] / 100, start = values["size"] / 100;
        double span = Math.Max(values["softness"] / 100, 1e-6);
        double halfWidth = source.Width / 2.0, halfHeight = source.Height / 2.0;

        render.For(area.Height, 1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            var original = source.Row(area.Y + y).Slice(area.X, area.Width);
            double dy = (area.Y + y + 0.5 - halfHeight) / halfHeight;
            for (int x = 0; x < row.Length; x++)
            {
                double dx = (area.X + x + 0.5 - halfWidth) / halfWidth;
                // 1 in the corners.
                double distance = Math.Sqrt((dx * dx + dy * dy) / 2);
                double t = Math.Clamp((distance - start) / span, 0, 1);
                double keep = 1 - amount * t * t * (3 - 2 * t);
                var p = original[x];
                row[x] = new Bgra(
                    (byte)(p.B * keep + 0.5), (byte)(p.G * keep + 0.5), (byte)(p.R * keep + 0.5), p.A);
            }
        });
    }
}
