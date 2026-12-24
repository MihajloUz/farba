using Palitra.Core;
using Palitra.Tools.Effects;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class NoiseEffectTests
{
    private static Surface Flat(Bgra color, int width = 100, int height = 80)
    {
        var s = new Surface(width, height);
        for (int y = 0; y < height; y++) s.Row(y).Fill(color);
        return s;
    }

    private static List<Bgra> Pixels(Surface s) =>
        [.. Enumerable.Range(0, s.Height).SelectMany(y => s.Row(y).ToArray())];

    [Theory]
    [InlineData("add-noise", "Add noise", "amount", "color", "seed")]
    [InlineData("reduce-noise", "Reduce noise", "radius", "strength")]
    public void Is_in_the_noise_menu(string id, string name, params string[] settings)
    {
        var effect = Effect(id);
        Assert.Equal((name, "Noise"), (effect.Name, effect.Menu));
        Assert.Equal(settings, effect.Settings.Select(s => s.Id));
    }

    [Fact]
    public void Added_noise_scatters_around_the_old_value_and_keeps_alpha()
    {
        var result = Pixels(Render("add-noise", Flat(new Bgra(100, 120, 140, 90)), settings: ("amount", 20)));

        Assert.InRange(result.Average(p => p.G), 118, 122);
        double spread = Math.Sqrt(result.Average(p => Math.Pow(p.G - 120, 2)));
        Assert.InRange(spread, 12, 28);
        Assert.All(result, p => Assert.Equal(90, p.A));
        // Without color the three channels move together.
        Assert.All(result, p => Assert.Equal((p.G - 20, p.G + 20), (p.B, p.R)));
    }

    [Fact]
    public void Color_noise_moves_the_channels_apart()
    {
        var result = Pixels(Render("add-noise", Flat(new Bgra(128, 128, 128, 255)), settings: [("amount", 20), ("color", 100)]));
        Assert.True(result.Count(p => p.B != p.G || p.G != p.R) > result.Count / 2);
    }

    [Fact]
    public void The_seed_decides_the_noise_and_areas_match()
    {
        var source = Noise(60, 40, opaque: false);
        var one = Render("add-noise", source, settings: ("seed", 5));
        Assert.Equal(Pixels(one), Pixels(Render("add-noise", source, settings: ("seed", 5))));
        Assert.NotEqual(Pixels(one), Pixels(Render("add-noise", source, settings: ("seed", 6))));

        var area = new RectI(20, 3, 17, 30);
        var part = Render("add-noise", source, area, [("seed", 5)]);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(one.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }

    [Fact]
    public void Reducing_smooths_noise_but_keeps_a_strong_edge()
    {
        var source = Flat(new Bgra(60, 60, 60, 255), 60, 40);
        for (int y = 0; y < 40; y++) source.Row(y)[30..].Fill(new Bgra(200, 200, 200, 255));
        var random = new Random(3);
        for (int y = 0; y < 40; y++)
            for (int x = 0; x < 60; x++)
            {
                byte v = (byte)(source[x, y].G + random.Next(-10, 11));
                source[x, y] = new Bgra(v, v, v, 255);
            }

        var result = Render("reduce-noise", source, settings: [("radius", 3), ("strength", 30)]);

        double Spread(Surface s) => Math.Sqrt(Enumerable.Range(0, 40)
            .SelectMany(y => Enumerable.Range(0, 30).Select(x => Math.Pow(s[x, y].G - 60, 2))).Average());
        Assert.True(Spread(result) < Spread(source) / 2);
        for (int y = 0; y < 40; y++)
        {
            Assert.InRange(result[29, y].G, 50, 70);
            Assert.InRange(result[30, y].G, 190, 210);
        }
    }

    [Theory]
    [InlineData("add-noise", "amount")]
    [InlineData("reduce-noise", "strength")]
    public void Zero_keeps_every_byte_and_transparent_pixels_are_left_alone(string id, string setting)
    {
        var source = Noise(30, 20, opaque: false);
        source[0, 0] = new Bgra(9, 8, 7, 0);
        Assert.Equal(Pixels(source), Pixels(Render(id, source, settings: (setting, 0))));
        Assert.Equal(new Bgra(9, 8, 7, 0), Render(id, source)[0, 0]);
    }

    [Fact]
    public void Reducing_ignores_hidden_colors_and_areas_match()
    {
        var half = Flat(new Bgra(0, 0, 255, 0), 40, 20);
        for (int y = 0; y < 20; y++) half.Row(y)[20..].Fill(new Bgra(40, 0, 200, 255));
        var same = Render("reduce-noise", half, settings: ("strength", 50));
        Assert.Equal(Pixels(half), Pixels(same));

        var source = Noise(60, 40, opaque: false);
        var whole = Render("reduce-noise", source);
        var area = new RectI(20, 3, 17, 30);
        var part = Render("reduce-noise", source, area);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }
}
