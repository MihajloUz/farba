using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// A gray relief of the picture, taking lightness for height, lit from the angle given in
/// degrees clockwise from the right.
/// </summary>
internal sealed class Emboss : IEffect
{
    public string Id => "emboss";
    public string Name => "Emboss";
    public string Menu => "Stylize";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
        [new("angle", "Light angle", -180, 180, -135, 1), new("strength", "Strength", 10, 500, 100, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("angle", -135), new("strength", 100)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        double angle = values["angle"] * Math.PI / 180, strength = values["strength"] / 100;
        float lightX = (float)(Math.Cos(angle) * strength), lightY = (float)(Math.Sin(angle) * strength);

        render.For(area.Height, 1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            for (int x = 0; x < row.Length; x++)
            {
                int atX = area.X + x, atY = area.Y + y;
                var p = source[atX, atY];
                if (p.A == 0)
                {
                    row[x] = p;
                    continue;
                }
                var (across, down) = Relief.Slope(
                    source, atX, atY, static c => 0.299f * c.R + 0.587f * c.G + 0.114f * c.B);
                // A slope is lit when it rises away from the light.
                byte gray = (byte)Math.Clamp(128.5f - across * lightX - down * lightY, 0, 255);
                row[x] = new Bgra(gray, gray, gray, p.A);
            }
        });
    }
}
