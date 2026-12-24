using Farba.Core;
using Farba.Tools.Adjustments;
using Xunit;
using static Farba.Tools.Tests.AdjustmentHelpers;

namespace Farba.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class InvertAlphaTests
{
    [Fact]
    public void Invert_alpha_changes_only_alpha() =>
        Assert.Equal(Rgb(10, 20, 30, 55), Run("invert-alpha", Rgb(10, 20, 30, 200)));
}
