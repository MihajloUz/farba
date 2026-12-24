using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class PosterizeTests
{
    [Theory]
    [InlineData(2, 127, 0)]
    [InlineData(2, 128, 255)]
    [InlineData(3, 100, 128)]   // steps 0, 127.5, 255
    [InlineData(16, 100, 102)]  // steps of 17
    public void Posterize_rounds_to_the_nearest_step(double levels, int input, int expected) =>
        Assert.Equal(Rgb(expected, expected, expected), Run("posterize", Rgb(input, input, input),
            ("red", levels), ("green", levels), ("blue", levels)));

    [Fact]
    public void Posterize_channels_are_separate_and_start_linked_at_16()
    {
        var settings = Find("posterize").Settings;
        Assert.All(settings, s => Assert.Equal((2.0, 64.0, 16.0, "levels"), (s.Minimum, s.Maximum, s.Default, s.LinkGroup)));
        Assert.Equal(Rgb(0, 102, 128), Run("posterize", Rgb(100, 100, 100), ("red", 2), ("blue", 3)));
    }
}
