using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class ExposureTests
{
    // sRGB 128 is 0.21586 linear; one stop doubles it to 0.43172, which encodes as 175.6.
    [Theory]
    [InlineData(1, 128, 176)]
    [InlineData(0, 128, 128)]
    [InlineData(1, 0, 0)]
    [InlineData(3, 200, 255)]
    public void Exposure_scales_linear_light(double stops, int input, int expected) =>
        Assert.Equal(Rgb(expected, expected, expected), Run("exposure", Rgb(input, input, input), ("exposure", stops)));

    [Fact]
    public void Defaults_change_nothing() => AssertDefaultsChangeNothing("exposure");
}
