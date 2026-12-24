using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class HueSaturationTests
{
    [Theory]
    [InlineData(255, 0, 0, 120, 100, 0, 0, 255, 0)]      // red turned a third is green
    [InlineData(255, 0, 0, -120, 100, 0, 0, 0, 255)]
    [InlineData(200, 100, 50, 0, 0, 0, 125, 125, 125)]   // no saturation: HSL lightness (200+50)/2
    [InlineData(255, 0, 0, 0, 100, 50, 255, 128, 128)]   // halfway to white
    [InlineData(255, 0, 0, 0, 100, -50, 128, 0, 0)]      // halfway to black
    [InlineData(150, 100, 100, 0, 200, 0, 175, 75, 75)]  // saturation 0.2 doubled around lightness 125
    public void Hue_saturation_works_in_hsl(
        int r, int g, int b, double hue, double saturation, double lightness, int toR, int toG, int toB) =>
        Assert.Equal(Rgb(toR, toG, toB), Run("hue-saturation", Rgb(r, g, b),
            ("hue", hue), ("saturation", saturation), ("lightness", lightness)));

    [Fact]
    public void Defaults_change_nothing() => AssertDefaultsChangeNothing("hue-saturation");
}
