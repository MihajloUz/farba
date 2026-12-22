using Palitra.Core;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class DropShadowTests
{
    private static readonly Bgra Blue = new(255, 0, 0, 255), White = new(255, 255, 255, 255);

    /// <summary>A white 10x10 square in the middle of a transparent 40x40 picture.</summary>
    private static Surface Square()
    {
        var s = new Surface(40, 40);
        for (int y = 15; y < 25; y++) s.Row(y)[15..25].Fill(White);
        return s;
    }

    [Theory]
    [InlineData("drop-shadow", "Drop shadow", "Stylize", "offset-x offset-y blur opacity")]
    public void Is_in_its_menu(string id, string name, string menu, string settings)
    {
        var effect = Effect(id);
        Assert.Equal((name, menu), (effect.Name, effect.Menu));
        Assert.Equal(settings.Split(' '), effect.Settings.Select(s => s.Id));
    }

    [Theory]
    [InlineData("drop-shadow")]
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
    public void Drop_shadow_lies_under_the_picture_in_the_chosen_color()
    {
        var result = Render("drop-shadow", Square(), Blue,
            settings: [("offset-x", 5), ("offset-y", 3), ("blur", 0), ("opacity", 100)]);

        Assert.Equal(White, result[20, 20]);
        Assert.Equal(Blue, result[29, 27]);
        Assert.Equal(default, result[30, 27]);
        Assert.Equal(default, result[14, 20]);

        var faint = Render("drop-shadow", Square(), Blue,
            settings: [("offset-x", 5), ("offset-y", 3), ("blur", 0), ("opacity", 50)]);
        Assert.Equal(new Bgra(255, 0, 0, 128), faint[29, 27]);
    }

    [Fact]
    public void A_blurred_shadow_is_soft_and_keeps_its_color()
    {
        var result = Render("drop-shadow", Square(), Blue, settings: [("blur", 8), ("opacity", 100)]);
        var edge = result[37, 30];
        Assert.InRange(edge.A, 1, 254);
        Assert.Equal((255, 0, 0), (edge.B, edge.G, edge.R));
    }
}
