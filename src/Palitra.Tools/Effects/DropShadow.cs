using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Puts a shifted, blurred silhouette of the layer under it, in the chosen color. The layer
/// needs transparent room around its content for the shadow to show.
/// </summary>
internal sealed class DropShadow : IEffect
{
    public string Id => "drop-shadow";
    public string Name => "Drop shadow";
    public string Menu => "Stylize";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
    [
        new("offset-x", "Offset to the right", -200, 200, 10, 1),
        new("offset-y", "Offset down", -200, 200, 10, 1),
        new("blur", "Blur", 0, 200, 8, 1),
        new("opacity", "Opacity", 0, 100, 60, 1),
    ];
    public AdjustmentParameters Defaults =>
        new SliderValues(Settings.Select(s => KeyValuePair.Create(s.Id, s.Default)));
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        int dx = (int)Math.Round(values["offset-x"]), dy = (int)Math.Round(values["offset-y"]);
        var color = render.Color;
        double opacity = color.A / 255.0 * values["opacity"] / 100;

        var shadow = new Surface(source.Width, source.Height);
        render.For(source.Height, 0.2, () => 0, (y, _) =>
        {
            var row = shadow.Row(y);
            bool inside = (uint)(y - dy) < (uint)source.Height;
            for (int x = 0; x < row.Length; x++)
            {
                byte alpha = inside && (uint)(x - dx) < (uint)source.Width ? source[x - dx, y - dy].A : (byte)0;
                row[x] = color with { A = (byte)(alpha * opacity + 0.5) };
            }
        });
        GaussianBlur.Blur(render, values["blur"] / 2, result, 0.7, shadow);

        render.For(area.Height, 0.1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            var original = source.Row(area.Y + y).Slice(area.X, area.Width);
            for (int x = 0; x < row.Length; x++)
                row[x] = Layers.Over(original[x], row[x].A == 0 ? default : row[x]);
        });
    }
}
