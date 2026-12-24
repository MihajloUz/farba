using System.Runtime.Intrinsics;
using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// A blur that averages each pixel along its own path around or through a center: an arc for
/// radial blur, a ray for zoom blur. About one sample per pixel of path, at most 128.
/// </summary>
internal sealed class PathBlur : IEffect
{
    private const int MostSamples = 128;

    private readonly bool _turn;
    private readonly string _strength;

    private PathBlur(bool turn, string id, string name, AdjustmentSetting strength)
    {
        (_turn, Id, Name, _strength) = (turn, id, name, strength.Id);
        Settings =
        [
            strength,
            new("center-x", "Center, left to right", -100, 100, 0, 1),
            new("center-y", "Center, top to bottom", -100, 100, 0, 1),
        ];
    }

    public static PathBlur Radial() =>
        new(turn: true, "radial-blur", "Radial blur", new("angle", "Angle", 0, 360, 5, 1));

    public static PathBlur Zoom() =>
        new(turn: false, "zoom-blur", "Zoom blur", new("amount", "Amount", 0, 100, 10, 1));

    public string Id { get; }
    public string Name { get; }
    public string Menu => "Blurs";
    public IReadOnlyList<AdjustmentSetting> Settings { get; }
    public AdjustmentParameters Defaults =>
        new SliderValues(Settings.Select(s => KeyValuePair.Create(s.Id, s.Default)));
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        // Radians of arc, or the change of distance as a share of it.
        double spread = _turn ? values[_strength] * Math.PI / 180 : values[_strength] / 100;
        // The center settings reach from one edge of the picture to the other.
        double centerX = source.Width * (1 + values["center-x"] / 100) / 2;
        double centerY = source.Height * (1 + values["center-y"] / 100) / 2;

        // Each sample is the offset from the center turned and scaled: (a, -b; b, a).
        var steps = new (double A, double B)[MostSamples + 1][];
        for (int n = 2; n <= MostSamples; n++)
            steps[n] = [.. Enumerable.Range(0, n).Select(i =>
            {
                double at = spread * ((double)i / (n - 1) - 0.5);
                return _turn ? (Math.Cos(at), Math.Sin(at)) : (1 + at, 0.0);
            })];

        render.For(area.Height, 1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            double dy = area.Y + y + 0.5 - centerY;
            for (int x = 0; x < row.Length; x++)
            {
                double dx = area.X + x + 0.5 - centerX;
                double length = Math.Sqrt(dx * dx + dy * dy) * spread;
                if (length <= 0.5)
                {
                    row[x] = source[area.X + x, area.Y + y];
                    continue;
                }
                var samples = steps[(int)Math.Min(Math.Ceiling(length) + 1, MostSamples)];
                var sum = Vector128<float>.Zero;
                foreach (var (a, b) in samples)
                    sum += Premultiplied.At(source, centerX + dx * a - dy * b - 0.5, centerY + dx * b + dy * a - 0.5);
                row[x] = Premultiplied.ToPixel(sum * (1f / samples.Length));
            }
        });
    }
}
