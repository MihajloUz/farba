using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class BrushTipTests
{
    private static BrushTool Square(Canvas c, double size)
    {
        c.Context.BrushTip = BrushTip.Square;
        c.Context.BrushSize = size;
        c.Context.Hardness = 1;
        c.Context.Antialias = false;
        return new BrushTool(c.Context, c.Begin, c.Coverage);
    }

    [Fact]
    public void Square_tip_covers_a_square()
    {
        var c = new Canvas(20, 20);

        Drag(Square(c, 6), 10, 10, 10, 10);

        Assert.Equal(36, c.Count(p => p == Black));
        Assert.Equal(Black, c.Surface[7, 7]);
        Assert.Equal(Black, c.Surface[12, 12]);
    }

    [Fact]
    public void Square_tip_sweeps_a_solid_diagonal()
    {
        var c = new Canvas(30, 30);

        Drag(Square(c, 4), 5, 5, 25, 25);

        for (int i = 5; i < 25; i++)
            Assert.Equal(Black, c.Surface[i, i]);
        Assert.Equal(Black, c.Surface[3, 3]);
        Assert.Equal(Black, c.Surface[26, 23]);
        Assert.Equal(Clear, c.Surface[20, 5]);
    }
}
