using Palitra.Core;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class RadialAndZoomBlurTests
{
    /// <summary>A white dot 20 pixels right of the middle of a black 61x61 picture.</summary>
    private static Surface Dot()
    {
        var s = new Surface(61, 61);
        for (int y = 0; y < 61; y++) s.Row(y).Fill(new Bgra(0, 0, 0, 255));
        for (int y = 29; y <= 31; y++) s.Row(y)[49..52].Fill(new Bgra(255, 255, 255, 255));
        return s;
    }

    [Theory]
    [InlineData("radial-blur", "Radial blur", "angle")]
    [InlineData("zoom-blur", "Zoom blur", "amount")]
    public void Is_in_the_blurs_menu(string id, string name, string strength)
    {
        var effect = Effect(id);
        Assert.Equal((name, "Blurs"), (effect.Name, effect.Menu));
        Assert.Equal([strength, "center-x", "center-y"], effect.Settings.Select(s => s.Id));
    }

    [Fact]
    public void Radial_blur_smears_around_the_middle()
    {
        var result = Render("radial-blur", Dot(), settings: ("angle", 40));

        // 15 degrees round the circle of radius 20, and straight outwards.
        Assert.True(result[49, 35].G > 30);
        Assert.True(result[49, 25].G > 30);
        Assert.Equal(0, result[57, 30].G);
    }

    [Fact]
    public void Zoom_blur_smears_towards_and_away_from_the_middle()
    {
        var result = Render("zoom-blur", Dot(), settings: ("amount", 40));

        Assert.True(result[46, 30].G > 20);
        Assert.True(result[54, 30].G > 20);
        Assert.Equal(0, result[50, 36].G);
    }

    [Fact]
    public void The_center_can_be_moved()
    {
        // Centered on the dot itself, the dot stays where it is.
        var result = Render("zoom-blur", Dot(), settings: [("amount", 40), ("center-x", 66.6667), ("center-y", 0)]);
        Assert.Equal(255, result[50, 30].G);
    }

    [Theory]
    [InlineData("radial-blur", "angle")]
    [InlineData("zoom-blur", "amount")]
    public void Strength_zero_keeps_every_byte(string id, string strength)
    {
        var source = Noise(30, 20, opaque: false);
        source[0, 0] = new Bgra(9, 8, 7, 0);
        var result = Render(id, source, settings: (strength, 0));
        for (int y = 0; y < 20; y++) Assert.Equal(source.Row(y).ToArray(), result.Row(y).ToArray());
    }

    [Theory]
    [InlineData("radial-blur")]
    [InlineData("zoom-blur")]
    public void Flat_stays_flat_hidden_colors_stay_hidden_and_areas_match(string id)
    {
        var flat = new Surface(50, 40);
        for (int y = 0; y < 40; y++) flat.Row(y).Fill(new Bgra(13, 201, 77, 90));
        var same = Render(id, flat);
        for (int y = 0; y < 40; y++) Assert.Equal(flat.Row(y).ToArray(), same.Row(y).ToArray());

        var half = new Surface(50, 40);
        for (int y = 0; y < 40; y++)
        {
            half.Row(y)[..25].Fill(new Bgra(0, 0, 255, 0));
            half.Row(y)[25..].Fill(new Bgra(255, 0, 0, 255));
        }
        var whole = Render(id, half);
        for (int y = 0; y < 40; y++)
            foreach (var p in whole.Row(y))
                if (p.A > 0) Assert.Equal((255, 0, 0), (p.B, p.G, p.R));

        var area = new RectI(20, 5, 17, 30);
        var part = Render(id, half, area);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }
}
