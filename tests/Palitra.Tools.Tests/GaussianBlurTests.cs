using Palitra.Core;
using Palitra.Tools.Adjustments;
using Palitra.Tools.Effects;
using Xunit;

namespace Palitra.Tools.Tests;

public class GaussianBlurTests
{
    private static IEffect Blur => EffectCatalog.All.Single(e => e.Id == "gaussian-blur");

    private static Surface Run(Surface source, double radius, RectI? area = null, CancellationToken? cancel = null)
    {
        var at = area ?? new RectI(0, 0, source.Width, source.Height);
        var result = new Surface(at.Width, at.Height);
        Blur.Render(new EffectRender(source, at, result, default, cancel ?? CancellationToken.None),
            new SliderValues([new("radius", radius)]));
        return result;
    }

    private static Surface Noise(int width, int height, bool opaque = true)
    {
        var random = new Random(1);
        var s = new Surface(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                s[x, y] = new Bgra((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256),
                    opaque ? (byte)255 : (byte)random.Next(256));
        return s;
    }

    /// <summary>A plain two-pass Gaussian in doubles, repeating the border pixels.</summary>
    private static double[,] Reference(Surface s, double sigma, Func<Bgra, byte> channel)
    {
        int reach = (int)Math.Ceiling(4 * sigma);
        var weights = Enumerable.Range(-reach, 2 * reach + 1).Select(i => Math.Exp(-i * i / (2 * sigma * sigma))).ToArray();
        double total = weights.Sum();
        double Pass(Func<int, double> at, int i, int length) =>
            weights.Select((w, k) => w * at(Math.Clamp(i + k - reach, 0, length - 1))).Sum() / total;
        var across = new double[s.Width, s.Height];
        for (int y = 0; y < s.Height; y++)
            for (int x = 0; x < s.Width; x++) across[x, y] = Pass(i => channel(s[i, y]), x, s.Width);
        var down = new double[s.Width, s.Height];
        for (int y = 0; y < s.Height; y++)
            for (int x = 0; x < s.Width; x++) down[x, y] = Pass(i => across[x, i], y, s.Height);
        return down;
    }

    [Theory]
    [InlineData(1, 1.5)]
    [InlineData(4, 1.5)]
    [InlineData(12, 4)]   // three box passes stand in for the Gaussian from here on
    [InlineData(40, 4)]
    public void Matches_a_Gaussian_of_half_the_radius(int radius, double tolerance)
    {
        var source = Noise(70, 50);
        var result = Run(source, radius);
        var expected = Reference(source, radius / 2.0, p => p.G);

        for (int y = 0; y < 50; y++)
            for (int x = 0; x < 70; x++)
            {
                Assert.InRange(result[x, y].G, expected[x, y] - tolerance, expected[x, y] + tolerance);
                Assert.Equal(255, result[x, y].A);
            }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(200)]
    public void A_flat_picture_stays_exactly_as_it_is(int radius)
    {
        var color = new Bgra(13, 201, 77, 90);
        var source = new Surface(40, 30);
        for (int y = 0; y < 30; y++) source.Row(y).Fill(color);

        var result = Run(source, radius);

        for (int y = 0; y < 30; y++)
            foreach (var p in result.Row(y)) Assert.Equal(color, p);
    }

    [Fact]
    public void Radius_zero_keeps_every_byte()
    {
        var source = Noise(20, 10, opaque: false);
        source[0, 0] = new Bgra(9, 8, 7, 0);
        var result = Run(source, 0);
        for (int y = 0; y < 10; y++) Assert.Equal(source.Row(y).ToArray(), result.Row(y).ToArray());
    }

    [Theory]
    [InlineData(5)]
    [InlineData(30)]
    public void Colors_hidden_under_transparency_do_not_bleed(int radius)
    {
        var source = new Surface(60, 20);
        for (int y = 0; y < 20; y++)
        {
            source.Row(y)[..30].Fill(new Bgra(0, 0, 255, 0));
            source.Row(y)[30..].Fill(new Bgra(255, 0, 0, 255));
        }
        var result = Run(source, radius);
        for (int y = 0; y < 20; y++)
            foreach (var p in result.Row(y))
                if (p.A > 0) Assert.Equal((255, 0, 0), (p.B, p.G, p.R));
        Assert.InRange(result[29, 10].A, 1, 254);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(25)]
    public void An_area_comes_out_as_part_of_the_whole(int radius)
    {
        var source = Noise(90, 70, opaque: false);
        var whole = Run(source, radius);
        var area = new RectI(33, 0, 21, 40);

        var part = Run(source, radius, area);

        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }

    [Fact]
    public void A_cancelled_render_stops()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => Run(Noise(50, 50), 10, cancel: cancel.Token));
    }

    [Fact]
    public void Is_in_the_catalog_with_a_visible_default()
    {
        Assert.Equal("Gaussian blur", Blur.Name);
        Assert.True(Blur.HasDialog);
        var radius = Assert.Single(Blur.Settings);
        Assert.Equal((0, 200, 2), (radius.Minimum, radius.Maximum, radius.Default));
    }
}
