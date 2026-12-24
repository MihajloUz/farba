using Palitra.Core;
using Xunit;
using static Palitra.Tools.Tests.EffectHelpers;

namespace Palitra.Tools.Tests;

public class MedianTests
{
    /// <summary>The same answer by sorting every window, colors counted as often as their alpha.</summary>
    private static Bgra Slow(Surface s, int x, int y, int radius)
    {
        var window = new List<Bgra>();
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
                window.Add(s[Math.Clamp(x + dx, 0, s.Width - 1), Math.Clamp(y + dy, 0, s.Height - 1)]);
        byte alpha = window.Select(p => p.A).Order().ElementAt(window.Count / 2);
        if (alpha == 0) return default;
        long total = window.Sum(p => (long)p.A);
        byte Middle(Func<Bgra, byte> channel)
        {
            long seen = 0;
            foreach (var p in window.OrderBy(channel))
                if ((seen += p.A) * 2 >= total) return channel(p);
            throw new InvalidOperationException();
        }
        return new Bgra(Middle(p => p.B), Middle(p => p.G), Middle(p => p.R), alpha);
    }

    [Fact]
    public void Is_in_the_noise_menu()
    {
        var effect = Effect("median");
        Assert.Equal(("Median", "Noise"), (effect.Name, effect.Menu));
        Assert.Equal(["radius"], effect.Settings.Select(s => s.Id));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(9, false)]
    public void Matches_sorting_each_window(int radius, bool opaque)
    {
        var source = Noise(23, 17, opaque);
        var result = Render("median", source, settings: ("radius", radius));
        for (int y = 0; y < 17; y++)
            for (int x = 0; x < 23; x++) Assert.Equal(Slow(source, x, y, radius), result[x, y]);
    }

    [Fact]
    public void An_area_comes_out_as_part_of_the_whole()
    {
        var source = Noise(60, 40, opaque: false);
        var whole = Render("median", source, settings: ("radius", 4));
        var area = new RectI(20, 3, 17, 30);
        var part = Render("median", source, area, [("radius", 4)]);
        for (int y = 0; y < area.Height; y++)
            Assert.Equal(whole.Row(area.Y + y).Slice(area.X, area.Width).ToArray(), part.Row(y).ToArray());
    }

    [Fact]
    public void Radius_zero_keeps_every_byte_and_flat_stays_flat()
    {
        var source = Noise(20, 10, opaque: false);
        source[0, 0] = new Bgra(9, 8, 7, 0);
        var same = Render("median", source, settings: ("radius", 0));
        for (int y = 0; y < 10; y++) Assert.Equal(source.Row(y).ToArray(), same.Row(y).ToArray());

        var flat = new Surface(30, 20);
        for (int y = 0; y < 20; y++) flat.Row(y).Fill(new Bgra(13, 201, 77, 3));
        var still = Render("median", flat, settings: ("radius", 5));
        for (int y = 0; y < 20; y++) Assert.Equal(flat.Row(y).ToArray(), still.Row(y).ToArray());
    }
}
