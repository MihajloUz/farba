using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class TemperatureTintTests
{
    [Theory]
    [InlineData(100, 0, 130, 100, 140)]  // warmer: red up 30%, blue down 30%
    [InlineData(-100, 0, 70, 100, 255)]
    [InlineData(0, 100, 100, 70, 200)]   // toward magenta: green down 30%
    public void Temperature_and_tint_change_channel_gains(double temperature, double tint, int r, int g, int b) =>
        Assert.Equal(Rgb(r, g, b), Run("temperature-tint", Rgb(100, 100, 200),
            ("temperature", temperature), ("tint", tint)));

    [Fact]
    public void Defaults_change_nothing() => AssertDefaultsChangeNothing("temperature-tint");
}
