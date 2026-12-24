using Palitra.Core;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class PixelateAndVignetteTests
{
    private static List<Bgra> Pixels(Surface s) =>
        [.. Enumerable.Range(0, s.Height).SelectMany(y => s.Row(y).ToArray())];

    private static Surface Flat(Bgra color, int width = 100, int height = 80)
    {
        var s = new Surface(width, height);
        for (int y = 0; y < height; y++) s.Row(y).Fill(color);
        return s;
    }

    [Theory]
    [InlineData("pixelate", "Pixelate", "Stylize", "size")]
    [InlineData("vignette", "Vignette", "Photo", "amount size softness")]
    public void Is_in_its_menu(string id, string name, string menu, string settings)
    {
        var effect = Effect(id);
        Assert.Equal((name, menu), (effect.Name, effect.Menu));
        Assert.Equal(settings.Split(' '), effect.Settings.Select(s => s.Id));
    }

    [Fact]
    public void Each_cell_takes_the_average_of_its_visible_colors()
    {
        var source = Flat(new Bgra(0, 0, 255, 0), 5, 3);   // transparent with a hidden color
        source[0, 0] = new Bgra(100, 0, 0, 200);
        source[1, 0] = new Bgra(200, 0, 0, 200);
        source[4, 2] = new Bgra(9, 8, 7, 255);             // alone in the cut-off last cell

        var result = Render("pixelate", source, settings: ("size", 2));

        foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            Assert.Equal(new Bgra(150, 0, 0, 100), result[x, y]);
        Assert.Equal(default, result[2, 0]);
        Assert.Equal(new Bgra(9, 8, 7, 255), result[4, 2]);
    }

    [Fact]
    public void A_cell_of_one_pixel_keeps_every_byte_and_areas_share_the_grid()
    {
        var source = Noise(60, 40, opaque: false);
        source[0, 0] = new Bgra(9, 8, 7, 0);
        Assert.Equal(Pixels(source), Pixels(Render("pixelate", source, settings: ("size", 1))));

        var whole = Render("pixelate", source, settings: ("size", 7));
        var area = new RectI(20, 3, 17, 30);
        var part = Render("pixelate", source, area, [("size", 7)]);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }

    [Fact]
    public void Vignette_darkens_towards_the_corners_and_leaves_the_middle()
    {
        var source = Flat(new Bgra(200, 180, 160, 90));

        var result = Render("vignette", source, settings: [("amount", 100), ("size", 50), ("softness", 50)]);

        Assert.Equal(new Bgra(200, 180, 160, 90), result[50, 40]);
        Assert.Equal(new Bgra(0, 0, 0, 90), result[0, 0]);
        Assert.Equal(result[0, 0], result[99, 79]);
        for (int x = 51; x < 100; x++) Assert.True(result[x, 40].B <= result[x - 1, 40].B);
    }

    [Fact]
    public void Vignette_amount_sets_the_strength_and_areas_match()
    {
        var source = Flat(new Bgra(200, 180, 160, 255));
        Assert.InRange(Render("vignette", source, settings: ("amount", 50))[0, 0].B, 99, 101);
        Assert.Equal(Pixels(source), Pixels(Render("vignette", source, settings: ("amount", 0))));

        var whole = Render("vignette", source, settings: ("softness", 100));
        var area = new RectI(0, 0, 17, 30);
        var part = Render("vignette", source, area, [("softness", 100)]);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(y).Slice(0, area.Width).ToArray(), part.Row(y).ToArray());
    }
}
