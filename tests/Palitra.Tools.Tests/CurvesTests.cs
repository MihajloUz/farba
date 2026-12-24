using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class CurvesTests
{
    private static readonly CurvePoint[] Line = [new(0, 0), new(255, 255)];

    private static CurvesSettings Curves(CurvesMode mode, CurvePoint[]? luminosity = null, CurvePoint[]? red = null) =>
        new(mode, luminosity ?? Line, red ?? Line, Line, Line);

    [Theory]
    [InlineData(128, 192)]
    [InlineData(0, 0)]
    [InlineData(255, 255)]
    public void A_curve_passes_through_its_points(int input, int expected) =>
        Assert.Equal(expected,
            Run("curves", Curves(CurvesMode.Rgb, red: [new(0, 0), new(128, 192), new(255, 255)]), Rgb(input, 7, 7)).R);

    [Fact]
    public void A_rising_set_of_points_never_makes_a_falling_curve()
    {
        var settings = Curves(CurvesMode.Rgb, red: [new(0, 0), new(100, 10), new(110, 240), new(255, 255)]);
        int last = 0;
        for (int v = 0; v < 256; v++)
        {
            int now = Run("curves", settings, Rgb(v, 0, 0)).R;
            Assert.True(now >= last, $"falls at {v}");
            last = now;
        }
    }

    [Fact]
    public void Points_are_sorted_and_the_last_of_a_repeated_input_wins()
    {
        var settings = Curves(CurvesMode.Rgb, red: [new(255, 0), new(0, 10), new(0, 255)]);
        Assert.Equal(245, Run("curves", settings, Rgb(10, 0, 0)).R);
    }

    [Fact]
    public void A_curve_is_flat_beyond_its_ends_and_one_point_makes_it_flat_everywhere()
    {
        var clipped = Curves(CurvesMode.Rgb, red: [new(100, 50), new(200, 250)]);
        Assert.Equal(50, Run("curves", clipped, Rgb(0, 0, 0)).R);
        Assert.Equal(250, Run("curves", clipped, Rgb(255, 0, 0)).R);
        Assert.Equal(90, Run("curves", Curves(CurvesMode.Rgb, red: [new(7, 90)]), Rgb(200, 0, 0)).R);
        Assert.Equal(200, Run("curves", Curves(CurvesMode.Rgb, red: []), Rgb(200, 0, 0)).R);
    }

    [Fact]
    public void The_luminosity_curve_shifts_all_channels_by_the_change_in_brightness()
    {
        // Luma of (200, 100, 50) is 124; the inverted line sends it to 131, so each channel gains 7.
        var settings = Curves(CurvesMode.Luminosity, luminosity: [new(0, 255), new(255, 0)]);
        Assert.Equal(Rgb(207, 107, 57, 40), Run("curves", settings, Rgb(200, 100, 50, 40)));
    }

    [Fact]
    public void Defaults_change_nothing()
    {
        AssertDefaultsChangeNothing("curves");
        var p = Rgb(3, 200, 77, 9);
        Assert.Equal(p, Run("curves", Curves(CurvesMode.Rgb), p));
    }
}
