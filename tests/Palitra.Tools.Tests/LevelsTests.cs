using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class LevelsTests
{
    private static readonly LevelsChannel Same = new(0, 255, 1, 0, 255);

    private static LevelsSettings Levels(LevelsChannel? rgb = null, LevelsChannel? red = null) =>
        new(rgb ?? Same, red ?? Same, Same, Same);

    [Theory]
    [InlineData(50, 200, 1.0, 0, 255, 125, 128)]   // halfway between the input points
    [InlineData(50, 200, 1.0, 0, 255, 40, 0)]
    [InlineData(50, 200, 1.0, 0, 255, 210, 255)]
    [InlineData(0, 200, 2.0, 0, 255, 50, 128)]     // square root of a quarter
    [InlineData(0, 255, 1.0, 10, 110, 51, 30)]     // a fifth of the way from 10 to 110
    [InlineData(0, 255, 1.0, 255, 0, 10, 245)]     // output points reversed
    public void Levels_map_input_range_to_output_range(
        byte inBlack, byte inWhite, double gamma, byte outBlack, byte outWhite, int input, int expected) =>
        Assert.Equal(Rgb(expected, expected, expected),
            Run("levels", Levels(new(inBlack, inWhite, gamma, outBlack, outWhite)), Rgb(input, input, input)));

    [Fact]
    public void A_channel_applies_before_the_common_levels()
    {
        // Red 100 is doubled to 200 by the channel, then the common curve halves it.
        var settings = Levels(rgb: new(0, 255, 1, 0, 128), red: new(0, 100, 1, 0, 200));
        Assert.Equal(Rgb(100, 50, 50), Run("levels", settings, Rgb(100, 100, 100)));
    }

    [Theory]
    // Black at or above white: white counts as one step above black.
    [InlineData(100, 100, 100, 0)]
    [InlineData(100, 100, 101, 255)]
    [InlineData(200, 50, 200, 0)]
    [InlineData(200, 50, 201, 255)]
    [InlineData(255, 255, 254, 0)]
    [InlineData(255, 255, 255, 255)]
    public void Levels_with_black_not_below_white_still_work(byte black, byte white, int input, int expected) =>
        Assert.Equal(expected, Run("levels", Levels(new(black, white, 1, 0, 255)), Rgb(input, input, input)).R);

    [Theory]
    [InlineData(0.0)]
    [InlineData(-3.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void A_senseless_gamma_does_not_throw(double gamma) =>
        Assert.Equal(255, Run("levels", Levels(new(0, 255, gamma, 0, 255)), Rgb(255, 255, 255)).R);

    [Fact]
    public void Defaults_change_nothing() => AssertDefaultsChangeNothing("levels");
}
