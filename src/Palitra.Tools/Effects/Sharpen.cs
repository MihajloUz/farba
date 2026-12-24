using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Unsharp masking: what a Gaussian blur takes away from a picture is added to it again, so
/// edges stand out more. Transparency stays as it is.
/// </summary>
internal sealed class Sharpen : IEffect
{
    public string Id => "sharpen";
    public string Name => "Sharpen";
    public string Menu => "Photo";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
        [new("amount", "Amount", 0, 500, 100, 1), new("radius", "Radius", 1, 100, 2, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("amount", 100), new("radius", 2)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        float amount = (float)(values["amount"] / 100);
        // The blurred picture goes into the result first and is replaced row by row.
        GaussianBlur.Blur(render, values["radius"] / 2, result, share: 0.9);

        render.For(area.Height, 0.1, () => 0, (y, _) =>
        {
            var original = source.Row(area.Y + y).Slice(area.X, area.Width);
            var row = result.Row(y);
            for (int x = 0; x < row.Length; x++)
            {
                var p = original[x];
                var soft = row[x];
                byte Channel(byte o, byte b) => (byte)Math.Clamp(o + amount * (o - b) + 0.5f, 0, 255);
                row[x] = amount == 0 || p.A == 0
                    ? p
                    : new Bgra(Channel(p.B, soft.B), Channel(p.G, soft.G), Channel(p.R, soft.R), p.A);
            }
        });
    }
}
