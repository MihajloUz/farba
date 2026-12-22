using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class BrushToolTests
{
    private static BrushTool Tool(Canvas c, double size, double hardness = 1, bool antialias = true)
    {
        c.Context.BrushSize = size;
        c.Context.Hardness = hardness;
        c.Context.Antialias = antialias;
        c.Context.SmoothPath = false; // these tests check the exact path
        return new BrushTool(c.Context);
    }

    private static void Click(ITool tool, double x, double y)
    {
        tool.PointerDown(At(x, y));
        tool.PointerUp(At(x, y));
    }

    [Fact]
    public void Fast_stroke_is_solid_along_its_whole_length()
    {
        var c = new Canvas(300, 200);

        Drag(Tool(c, 6), 5.5, 5.5, 290.5, 190.5);

        for (int i = 0; i <= 1000; i++)
        {
            double t = i / 1000.0;
            Assert.Equal(Black, c.Surface[(int)(5.5 + 285 * t), (int)(5.5 + 185 * t)]);
        }
        Assert.Equal(1, c.Edits);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void One_pixel_brush_leaves_no_gaps(bool antialias)
    {
        var c = new Canvas();

        Drag(Tool(c, 1, antialias: antialias), 0.9, 0.1, 19.9, 7.1);

        for (int x = 1; x < 19; x++)
            Assert.Contains(Enumerable.Range(0, 10), y => c.Surface[x, y].A > 0);
    }

    [Fact]
    public void Size_is_the_diameter()
    {
        var c = new Canvas(20, 20);

        Click(Tool(c, 6, antialias: false), 10, 10);

        Assert.Equal(Black, c.Surface[7, 10]);
        Assert.Equal(Black, c.Surface[12, 10]);
        Assert.Equal(Clear, c.Surface[6, 10]);
        Assert.Equal(Clear, c.Surface[13, 10]);
    }

    [Fact]
    public void Antialiasing_gives_partial_edge_pixels()
    {
        var c = new Canvas(20, 20);

        Click(Tool(c, 8), 10.5, 10.5);

        Assert.Equal(Black, c.Surface[10, 10]);
        Assert.InRange(c.Surface[14, 10].A, 1, 254);
    }

    [Fact]
    public void Without_antialiasing_pixels_are_all_or_nothing()
    {
        var c = new Canvas(20, 20);

        Click(Tool(c, 7, antialias: false), 10.5, 10.5);

        Assert.Equal(0, c.Count(p => p.A is > 0 and < 255));
    }

    [Fact]
    public void Low_hardness_fades_toward_the_edge()
    {
        var c = new Canvas(40, 40);

        Click(Tool(c, 20, hardness: 0), 20.5, 20.5);

        Assert.Equal(255, c.Surface[20, 20].A);
        Assert.True(c.Surface[23, 20].A > c.Surface[27, 20].A);
        Assert.InRange(c.Surface[27, 20].A, 1, 254);
    }

    [Fact]
    public void Soft_overlapping_segments_do_not_build_up()
    {
        var once = new Canvas(60, 30);
        Drag(Tool(once, 12, hardness: 0), 10.5, 15.5, 50.5, 15.5);

        var twice = new Canvas(60, 30);
        var tool = Tool(twice, 12, hardness: 0);
        tool.PointerDown(At(10.5, 15.5));
        tool.PointerMove(At(50.5, 15.5));
        tool.PointerMove(At(10.5, 15.5));
        tool.PointerUp(At(10.5, 15.5));

        for (int y = 0; y < 30; y++)
            Assert.Equal(once.Surface.Row(y).ToArray(), twice.Surface.Row(y).ToArray());
    }

    [Fact]
    public void Right_button_uses_secondary_color()
    {
        var c = new Canvas();

        Drag(Tool(c, 3), 1.5, 5.5, 10.5, 5.5, secondary: true);

        Assert.Equal(Red, c.Surface[5, 5]);
    }

    [Fact]
    public void Stroke_is_clipped_to_canvas_and_selection()
    {
        var c = new Canvas();
        c.Select((x, _) => x < 8 ? (byte)255 : x == 8 ? (byte)128 : (byte)0);

        Drag(Tool(c, 40), -100, -100, 100, 100);

        Assert.Equal(Black, c.Surface[0, 0]);
        Assert.Equal(128, c.Surface[8, 5].A);
        Assert.Equal(Clear, c.Surface[9, 5]);
    }

    [Fact]
    public void Cancel_restores_pixels()
    {
        var c = new Canvas(300, 200);
        var tool = Tool(c, 30, hardness: 0.5);
        tool.PointerDown(At(5, 5));
        tool.PointerMove(At(290, 190));

        tool.Cancel();

        Assert.Equal(0, c.Count(p => p != Clear));
        Assert.Equal(0, c.Edits);
    }
}
