using Palitra.Core;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class OutlineTests
{
    private static readonly Bgra Blue = new(255, 0, 0, 255), White = new(255, 255, 255, 255);

    private static List<Bgra> Pixels(Surface s) =>
        [.. Enumerable.Range(0, s.Height).SelectMany(y => s.Row(y).ToArray())];

    /// <summary>A white 10x10 square in the middle of a transparent 40x40 picture.</summary>
    private static Surface Square()
    {
        var s = new Surface(40, 40);
        for (int y = 15; y < 25; y++) s.Row(y)[15..25].Fill(White);
        return s;
    }

    [Theory]
    [InlineData("outline", "Outline", "Stylize", "width")]
    public void Is_in_its_menu(string id, string name, string menu, string settings)
    {
        var effect = Effect(id);
        Assert.Equal((name, menu), (effect.Name, effect.Menu));
        Assert.Equal(settings.Split(' '), effect.Settings.Select(s => s.Id));
    }

    [Theory]
    [InlineData("outline")]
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
    public void Outline_surrounds_the_shape_at_the_chosen_width()
    {
        var result = Render("outline", Square(), Blue, settings: ("width", 3));

        Assert.Equal(White, result[15, 20]);
        for (int x = 12; x < 15; x++) Assert.Equal(Blue, result[x, 20]);
        Assert.Equal(default, result[11, 20]);
        Assert.Equal(Blue, result[20, 27]);
        // Round at the corners: three out in both directions is farther than three.
        Assert.Equal(default, result[12, 12]);
        Assert.True(result[13, 13].A > 0);
    }

    [Fact]
    public void Outline_of_nothing_is_nothing()
    {
        var result = Render("outline", new Surface(10, 10), Blue);
        Assert.All(Pixels(result), p => Assert.Equal(default, p));
    }
}
