using Palitra.Core;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class EdgeEffectTests
{
    private static readonly Bgra Blue = new(255, 0, 0, 255);

    private static Surface Step()
    {
        var s = new Surface(20, 10);
        for (int y = 0; y < 10; y++)
        {
            s.Row(y)[..10].Fill(new Bgra(50, 50, 50, 255));
            s.Row(y)[10..].Fill(new Bgra(150, 150, 150, 255));
        }
        return s;
    }

    [Theory]
    [InlineData("edge-detect", "Edge detect", "Stylize", "strength")]
    [InlineData("emboss", "Emboss", "Stylize", "angle strength")]
    public void Is_in_its_menu(string id, string name, string menu, string settings)
    {
        var effect = Effect(id);
        Assert.Equal((name, menu), (effect.Name, effect.Menu));
        Assert.Equal(settings.Split(' '), effect.Settings.Select(s => s.Id));
    }

    [Theory]
    [InlineData("edge-detect")]
    [InlineData("emboss")]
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
    public void Edge_detect_lights_up_changes_only()
    {
        var result = Render("edge-detect", Step());
        Assert.Equal(new Bgra(0, 0, 0, 255), result[3, 5]);
        Assert.True(result[9, 5].G > 90 && result[10, 5].G > 90);
    }

    [Fact]
    public void Emboss_is_gray_where_flat_and_lit_from_the_angle()
    {
        var fromLeft = Render("emboss", Step(), settings: ("angle", 180));
        var fromRight = Render("emboss", Step(), settings: ("angle", 0));

        Assert.Equal(new Bgra(128, 128, 128, 255), fromLeft[3, 5]);
        // The step rises to the right, so it faces the left.
        Assert.True(fromLeft[10, 5].G > 160);
        Assert.True(fromRight[10, 5].G < 100);
    }

    [Theory]
    [InlineData("edge-detect")]
    [InlineData("emboss")]
    public void Transparent_pixels_and_their_hidden_colors_do_not_matter(string id)
    {
        var source = Noise(20, 10, opaque: false);
        for (int y = 0; y < 10; y++) source.Row(y)[..8].Fill(new Bgra(9, 8, 7, 0));
        var other = source.Clone();
        for (int y = 0; y < 10; y++) other.Row(y)[..8].Fill(new Bgra(200, 100, 50, 0));
        var one = Render(id, source);
        var two = Render(id, other);
        for (int y = 0; y < 10; y++)
        {
            Assert.Equal(one.Row(y)[8..].ToArray(), two.Row(y)[8..].ToArray());
            Assert.All(one.Row(y)[..8].ToArray(), p => Assert.Equal(new Bgra(9, 8, 7, 0), p));
        }
    }
}
