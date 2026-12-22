using Palitra.Core;
using Xunit;
using static Palitra.Core.Tests.TestImages;

namespace Palitra.Core.Tests;

public class CompositorTests
{
    private static Bgra Composite(Bgra bottom, Bgra top, BlendMode mode = BlendMode.Normal, byte opacity = 255, bool visible = true)
    {
        var layers = new[]
        {
            new Layer("bottom", new Surface(1, 1)),
            new Layer("top", new Surface(1, 1)) { BlendMode = mode, Opacity = opacity, Visible = visible },
        };
        layers[0].Surface[0, 0] = bottom;
        layers[1].Surface[0, 0] = top;
        var d = new Document(1, 1, layers);
        var target = new Surface(1, 1);
        Compositor.Render(d, new RectI(0, 0, 1, 1), target);
        return target[0, 0];
    }

    [Theory]
    [InlineData(128, 255)]
    [InlineData(255, 128)]
    public void Half_white_over_black_is_mid_grey(byte alpha, byte opacity)
    {
        var p = Composite(Black, new Bgra(255, 255, 255, alpha), opacity: opacity);
        Assert.InRange(p.R, 127, 128);
        Assert.InRange(p.G, 127, 128);
        Assert.InRange(p.B, 127, 128);
        Assert.Equal(255, p.A);
    }

    [Fact]
    public void Hidden_layers_are_skipped() => Assert.Equal(Red, Composite(Red, Blue, visible: false));

    [Fact]
    public void Colour_is_kept_straight_over_transparency()
    {
        var half = new Bgra(10, 200, 90, 128);
        Assert.Equal(half, Composite(default, half));
    }

    [Theory]
    [InlineData(BlendMode.Normal, 100)]
    [InlineData(BlendMode.Multiply, 78)]
    [InlineData(BlendMode.Additive, 255)]
    [InlineData(BlendMode.ColorBurn, 115)]
    [InlineData(BlendMode.ColorDodge, 255)]
    [InlineData(BlendMode.Reflect, 255)]
    [InlineData(BlendMode.Glow, 182)]
    [InlineData(BlendMode.Overlay, 188)]
    [InlineData(BlendMode.Difference, 100)]
    [InlineData(BlendMode.Negation, 210)]
    [InlineData(BlendMode.Lighten, 200)]
    [InlineData(BlendMode.Darken, 100)]
    [InlineData(BlendMode.Screen, 222)]
    [InlineData(BlendMode.Xor, 172)]
    public void Blend_modes_combine_grey_200_with_grey_100(BlendMode mode, int expected)
    {
        var p = Composite(new Bgra(200, 200, 200, 255), new Bgra(100, 100, 100, 255), mode);
        Assert.Equal(new Bgra((byte)expected, (byte)expected, (byte)expected, 255), p);
    }

    [Fact]
    public void The_area_is_written_to_the_top_left_of_the_target()
    {
        var d = new Document(300, 300);
        Pattern(d.Layers[0].Surface);
        var target = new Surface(281, 281);
        Compositor.Render(d, new RectI(10, 12, 280, 280), target);
        Assert.Equal(d.Layers[0].Surface[10, 12], target[0, 0]);
        Assert.Equal(d.Layers[0].Surface[289, 291], target[279, 279]);
        Assert.Equal(default, target[280, 279]);
        Assert.Equal(default, target[279, 280]);

        var one = new Surface(1, 1);
        Compositor.Render(d, new RectI(299, 299, 1, 1), one);
        Assert.Equal(d.Layers[0].Surface[299, 299], one[0, 0]);
    }

    [Theory]
    [InlineData(0, 0, 11, 10)]
    [InlineData(-1, 0, 5, 5)]
    [InlineData(96, 0, 5, 5)]
    public void A_small_target_or_an_area_off_the_canvas_is_refused(int x, int y, int w, int h)
    {
        var d = new Document(100, 100);
        Assert.Throws<ArgumentException>(() => Compositor.Render(d, new RectI(x, y, w, h), new Surface(10, 10)));
    }
}
