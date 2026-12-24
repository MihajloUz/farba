using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class BlackAndWhiteTests
{
    // 0.299 * 200 + 0.587 * 100 + 0.114 * 50 = 124.2
    [Fact]
    public void Black_and_white_uses_perceived_brightness() =>
        Assert.Equal(Rgb(124, 124, 124, 9), Run("black-and-white", Rgb(200, 100, 50, 9)));
}
