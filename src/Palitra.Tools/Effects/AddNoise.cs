using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Adds random, roughly bell-shaped grain. The noise of a pixel follows from the seed and its
/// place, so the same parameters give the same picture again.
/// </summary>
internal sealed class AddNoise : IEffect
{
    public string Id => "add-noise";
    public string Name => "Add noise";
    public string Menu => "Noise";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } =
    [
        new("amount", "Amount", 0, 100, 20, 1),
        new("color", "Color", 0, 100, 0, 1),
        new("seed", "Seed", 0, 9999, 0, 1),
    ];
    public AdjustmentParameters Defaults =>
        new SliderValues(Settings.Select(s => KeyValuePair.Create(s.Id, s.Default)));
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        // At full amount one standard deviation is the whole channel range divided by two.
        double strength = values["amount"] * 1.28;
        double color = values["color"] / 100;
        ulong seed = (ulong)values["seed"];

        render.For(area.Height, 1, () => 0, (y, _) =>
        {
            var row = result.Row(y);
            var original = source.Row(area.Y + y).Slice(area.X, area.Width);
            for (int x = 0; x < row.Length; x++)
            {
                var p = original[x];
                if (p.A == 0 || strength == 0)
                {
                    row[x] = p;
                    continue;
                }
                ulong place = (seed << 48) ^ ((ulong)(area.Y + y) << 24) ^ (ulong)(area.X + x);
                ulong first = Scramble(place), second = Scramble(place ^ 0x8000_0000_0000);
                double shared = Bell((uint)first);
                byte Add(byte value, double own) =>
                    (byte)Math.Clamp(Math.Round(value + strength * (shared + (own - shared) * color)), 0, 255);
                row[x] = new Bgra(
                    Add(p.B, Bell((uint)(first >> 32))),
                    Add(p.G, Bell((uint)second)),
                    Add(p.R, Bell((uint)(second >> 32))),
                    p.A);
            }
        });
    }

    /// <summary>The SplitMix64 mixing step: nearby inputs give unrelated outputs.</summary>
    private static ulong Scramble(ulong value)
    {
        value += 0x9E3779B97F4A7C15;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EB;
        return value ^ (value >> 31);
    }

    /// <summary>Four even random bytes added up: mean 0, standard deviation 1.</summary>
    private static double Bell(uint bits) =>
        ((bits & 255) + (bits >> 8 & 255) + (bits >> 16 & 255) + (bits >> 24) - 510.0) / 147.8;
}
