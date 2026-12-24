using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>Lays a blurred copy over the picture as light, so bright places shine outwards.</summary>
internal sealed class Glow : IEffect
{
    public string Id => "glow";
    public string Name => "Glow";
    public string Menu => "Photo";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
        [new("radius", "Radius", 1, 100, 10, 1), new("strength", "Strength", 0, 100, 50, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("radius", 10), new("strength", 50)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        int strength = (int)Math.Round(values["strength"] * 2.55);
        GaussianBlur.Blur(render, values["radius"] / 2, result, 0.9);

        render.For(area.Height, 0.1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            var original = source.Row(area.Y + y).Slice(area.X, area.Width);
            for (int x = 0; x < row.Length; x++)
            {
                var p = original[x];
                var light = row[x];
                // Screen: what is left of the way to white shrinks by the light's share.
                byte Screen(byte under, byte over) =>
                    (byte)(under + ((255 - under) * (over * strength / 255) + 127) / 255);
                row[x] = p.A == 0
                    ? p
                    : new Bgra(Screen(p.B, light.B), Screen(p.G, light.G), Screen(p.R, light.R), p.A);
            }
        });
    }
}
