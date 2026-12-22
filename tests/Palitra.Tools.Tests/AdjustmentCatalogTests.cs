using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.AdjustmentHelpers;

namespace Palitra.Tools.Tests;

/// <summary>Expected values are worked out by hand from the published formulas.</summary>
public class AdjustmentCatalogTests
{
    [Fact]
    public void The_list_is_in_menu_order() => Assert.Equal(
        ["auto-level", "black-and-white", "brightness-contrast", "curves", "exposure", "highlights-shadows",
         "hue-saturation", "invert-alpha", "invert-colors", "levels", "posterize", "sepia", "temperature-tint"],
        AdjustmentCatalog.All.Select(a => a.Id));

    [Theory]
    [InlineData("levels")]
    [InlineData("curves")]
    [InlineData("sepia")]
    public void Parameters_of_the_wrong_kind_are_a_programming_error(string id) =>
        Assert.Throws<ArgumentException>(() =>
            Find(id).Prepare(new WrongKind(), new Histogram()));

    private sealed record WrongKind : AdjustmentParameters;
}
