using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>Black where a color is even, bright where it changes, channel by channel.</summary>
internal sealed class EdgeDetect : IEffect
{
    public string Id => "edge-detect";
    public string Name => "Edge detect";
    public string Menu => "Stylize";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } = [new("strength", "Strength", 10, 500, 200, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("strength", 200)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        float strength = (float)(values["strength"] / 100);

        render.For(area.Height, 1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            for (int x = 0; x < row.Length; x++)
            {
                int atX = area.X + x, atY = area.Y + y;
                var p = source[atX, atY];
                byte Edge(Func<Bgra, float> channel)
                {
                    var (across, down) = Relief.Slope(source, atX, atY, channel);
                    return (byte)Math.Min(255, MathF.Sqrt(across * across + down * down) * strength + 0.5f);
                }
                row[x] = p.A == 0
                    ? p
                    : new Bgra(Edge(static c => c.B), Edge(static c => c.G), Edge(static c => c.R), p.A);
            }
        });
    }
}
