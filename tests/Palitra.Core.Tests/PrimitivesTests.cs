using Palitra.Core;
using Xunit;

namespace Palitra.Core.Tests;

public class PrimitivesTests
{
    [Fact]
    public void Intersect_of_separate_rectangles_is_empty() =>
        Assert.True(new RectI(0, 0, 5, 5).Intersect(new RectI(5, 0, 5, 5)).IsEmpty);

    [Fact]
    public void Clone_does_not_share_pixels()
    {
        var a = new Surface(2, 2);
        var b = a.Clone();
        b[1, 1] = new Bgra(1, 2, 3, 4);
        Assert.Equal(default, a[1, 1]);
    }
}
