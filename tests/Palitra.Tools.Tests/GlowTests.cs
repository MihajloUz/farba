using Palitra.Core;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class GlowTests
{
    private static readonly Bgra Blue = new(255, 0, 0, 255);

    private static List<Bgra> Pixels(Surface s) =>
        [.. Enumerable.Range(0, s.Height).SelectMany(y => s.Row(y).ToArray())];

    [Theory]
    [InlineData("glow", "Glow", "Photo", "radius strength")]
    public void Is_in_its_menu(string id, string name, string menu, string settings)
    {
        var effect = Effect(id);
        Assert.Equal((name, menu), (effect.Name, effect.Menu));
        Assert.Equal(settings.Split(' '), effect.Settings.Select(s => s.Id));
    }

    [Theory]
    [InlineData("glow")]
    public void An_area_comes_out_as_part_of_the_whole(string id)
    {
        var source = Noise(60, 40, opaque: false);
        for (int y = 0; y < 20; y++) source.Row(y)[..30].Clear();
        var whole = Render(id, source, Blue);
        var area = new RectI(20, 3, 17, 30);
        var part = Render(id, source, Blue, area);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }

    [Fact]
    public void Glow_brightens_around_light_places_and_keeps_alpha()
    {
        var source = new Surface(40, 40);
        for (int y = 0; y < 40; y++) source.Row(y).Fill(new Bgra(40, 40, 40, 200));
        for (int y = 15; y < 25; y++) source.Row(y)[15..25].Fill(new Bgra(240, 240, 240, 200));

        var result = Render("glow", source, settings: ("strength", 100));

        Assert.True(result[13, 20].G > 60);
        Assert.True(result[20, 20].G > 240);
        Assert.All(Pixels(result), p => Assert.Equal(200, p.A));
        Assert.Equal(Pixels(source), Pixels(Render("glow", source, settings: ("strength", 0))));
    }
}
