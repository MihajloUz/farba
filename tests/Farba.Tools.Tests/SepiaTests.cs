using Farba.Core;
using Farba.Tools.Adjustments;
using Xunit;
using static Farba.Tools.Tests.AdjustmentHelpers;

namespace Farba.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class SepiaTests
{
    // The common sepia matrix: (192.639, 171.568, 133.631) for (100, 150, 201).
    [Theory]
    [InlineData(100, 193, 172, 134)]
    [InlineData(50, 146, 161, 167)]
    [InlineData(0, 100, 150, 201)]
    public void Sepia_blends_toward_the_matrix_result(double intensity, int r, int g, int b) =>
        Assert.Equal(Rgb(r, g, b), Run("sepia", Rgb(100, 150, 201), ("intensity", intensity)));
}
