using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class OverwriteAndSpacingTests
{
    [Fact]
    public void Overwrite_replaces_alpha_too()
    {
        var c = new Canvas();
        c.Surface[2, 2] = White;
        c.Context.Primary = new Bgra(0, 0, 0, 100);
        c.Context.Overwrite = true;

        Drag(new PencilTool(c.Context, c.Begin, c.Coverage), 2.5, 2.5, 2.5, 2.5);

        Assert.Equal(new Bgra(0, 0, 0, 100), c.Surface[2, 2]);
    }

    [Fact]
    public void Overwrite_mixes_by_selection_coverage()
    {
        var c = new Canvas { Selection = (_, _) => 51 };
        c.Surface[2, 2] = White;
        c.Context.Primary = Black;
        c.Context.Overwrite = true;

        Drag(new PencilTool(c.Context, c.Begin, c.Coverage), 2.5, 2.5, 2.5, 2.5);

        Assert.Equal(new Bgra(204, 204, 204, 255), c.Surface[2, 2]);
    }

    [Fact]
    public void Wide_spacing_stamps_separate_dots_evenly_across_moves()
    {
        var c = new Canvas(60, 11);
        c.Context.BrushSize = 4;
        c.Context.Hardness = 1;
        c.Context.Antialias = false;
        c.Context.Spacing = 3; // 12 pixels between stamp centers
        var tool = new BrushTool(c.Context, c.Begin, c.Coverage);

        tool.PointerDown(At(5, 5));
        for (int x = 6; x <= 41; x++) tool.PointerMove(At(x, 5));
        tool.PointerUp(At(41, 5));

        var painted = Enumerable.Range(0, 60).Where(x => c.Surface[x, 5] != Clear);
        Assert.Equal([3, 4, 5, 6, 15, 16, 17, 18, 27, 28, 29, 30, 39, 40, 41, 42], painted);
    }
}
