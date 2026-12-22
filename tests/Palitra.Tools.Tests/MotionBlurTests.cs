using Palitra.Core;
using Palitra.Tools.Effects;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class MotionBlurTests
{
    private static Surface Dot()
    {
        var s = new Surface(21, 21);
        for (int y = 0; y < 21; y++) s.Row(y).Fill(new Bgra(0, 0, 0, 255));
        s[10, 10] = new Bgra(250, 250, 250, 255);
        return s;
    }

    [Fact]
    public void Is_in_the_blurs_menu()
    {
        var effect = Effect("motion-blur");
        Assert.Equal(("Motion blur", "Blurs"), (effect.Name, effect.Menu));
        Assert.Equal(["angle", "distance"], effect.Settings.Select(s => s.Id));
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(180, 1, 0)]
    [InlineData(90, 0, 1)]
    [InlineData(45, 1, 1)]   // clockwise on screen, where y grows downwards
    public void A_dot_smears_evenly_along_the_angle(double angle, int dx, int dy)
    {
        var result = Render("motion-blur", Dot(), settings: [("angle", angle), ("distance", 4)]);

        if (dx != 0 && dy != 0)
        {
            Assert.True(result[11, 11].G > 0 && result[9, 9].G > 0);
            Assert.Equal(0, result[11, 9].G + result[9, 11].G > result[11, 11].G ? 1 : 0);
            return;
        }
        for (int y = 0; y < 21; y++)
            for (int x = 0; x < 21; x++)
            {
                int along = (x - 10) * dx + (y - 10) * dy, across = (x - 10) * dy + (y - 10) * dx;
                Assert.Equal(across == 0 && Math.Abs(along) <= 2 ? 50 : 0, result[x, y].G);
            }
    }

    [Fact]
    public void Distance_zero_keeps_every_byte()
    {
        var source = Noise(20, 10, opaque: false);
        source[0, 0] = new Bgra(9, 8, 7, 0);
        var result = Render("motion-blur", source, settings: ("distance", 0));
        for (int y = 0; y < 10; y++) Assert.Equal(source.Row(y).ToArray(), result.Row(y).ToArray());
    }

    [Fact]
    public void Flat_pictures_stay_and_hidden_colors_do_not_bleed()
    {
        var source = new Surface(40, 10);
        for (int y = 0; y < 10; y++)
        {
            source.Row(y)[..20].Fill(new Bgra(0, 0, 255, 0));
            source.Row(y)[20..].Fill(new Bgra(255, 0, 0, 90));
        }
        var result = Render("motion-blur", source, settings: [("angle", 20), ("distance", 15)]);
        for (int y = 0; y < 10; y++)
        {
            foreach (var p in result.Row(y))
                if (p.A > 0) Assert.Equal((255, 0, 0), (p.B, p.G, p.R));
            Assert.Equal(new Bgra(255, 0, 0, 90), result[39, y]);
        }
    }

    [Fact]
    public void An_area_comes_out_as_part_of_the_whole()
    {
        var source = Noise(60, 40, opaque: false);
        var whole = Render("motion-blur", source, settings: [("angle", -33), ("distance", 25)]);
        var area = new RectI(20, 0, 17, 30);
        var part = Render("motion-blur", source, area, [("angle", -33), ("distance", 25)]);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }

    [Fact]
    public void A_cancelled_render_stops()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        var render = new EffectRender(Noise(30, 30), new RectI(0, 0, 30, 30), new Surface(30, 30), default, cancel.Token);
        var effect = Effect("motion-blur");
        Assert.ThrowsAny<OperationCanceledException>(
            () => effect.Render(render, (SliderValues)effect.Defaults));
    }
}
