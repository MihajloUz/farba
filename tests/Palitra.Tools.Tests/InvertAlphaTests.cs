using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class InvertAlphaTests
{
    [Fact]
    public void Invert_alpha_changes_only_alpha() =>
        Assert.Equal(Rgb(10, 20, 30, 55), Run("invert-alpha", Rgb(10, 20, 30, 200)));
}
