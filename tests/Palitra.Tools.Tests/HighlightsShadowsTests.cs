using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class HighlightsShadowsTests
{
    // y + s * y * (1-y)^2 + h * y^2 * (1-y), with y from 0 to 1.
    [Theory]
    [InlineData(64, 0, 100, 100)]
    [InlineData(192, 100, 0, 228)]
    [InlineData(0, 100, 100, 0)]
    [InlineData(255, -100, -100, 255)]
    public void Highlights_and_shadows_weight_by_brightness(int input, double highlights, double shadows, int expected) =>
        Assert.Equal(Rgb(expected, expected, expected), Run("highlights-shadows", Rgb(input, input, input),
            ("highlights", highlights), ("shadows", shadows)));

    [Fact]
    public void Defaults_change_nothing() => AssertDefaultsChangeNothing("highlights-shadows");
}
