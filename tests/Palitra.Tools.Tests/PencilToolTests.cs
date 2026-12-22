using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class PencilToolTests
{
    private readonly Canvas _canvas = new();
    private PencilTool Tool() => new(_canvas.Context, _canvas.Begin, _canvas.Coverage);

    [Fact]
    public void Fast_stroke_has_no_gaps()
    {
        Drag(Tool(), 0.5, 0.5, 19.5, 9.5);

        for (int x = 0; x < 20; x++)
            Assert.Contains(Enumerable.Range(0, 10), y => _canvas.Surface[x, y] == Black);
        Assert.Equal(20, _canvas.Count(p => p == Black));
        Assert.True(Assert.Single(_canvas.Edits).Committed);
    }

    [Fact]
    public void Click_paints_one_pixel()
    {
        var tool = Tool();
        tool.PointerDown(At(3.9, 4.1));
        tool.PointerUp(At(3.9, 4.1));

        Assert.Equal(Black, _canvas.Surface[3, 4]);
        Assert.Equal(1, _canvas.Count(p => p != Clear));
    }

    [Fact]
    public void Right_button_uses_secondary_color()
    {
        Drag(Tool(), 1.5, 1.5, 4.5, 1.5, secondary: true);

        Assert.Equal(Red, _canvas.Surface[2, 1]);
    }

    [Fact]
    public void Stroke_outside_canvas_is_clipped()
    {
        Drag(Tool(), -50.5, 5.5, 500.5, 5.5);

        Assert.Equal(20, _canvas.Count(p => p == Black));
    }

    [Fact]
    public void Stroke_stays_inside_selection()
    {
        _canvas.Selection = (x, _) => x < 5 ? (byte)255 : (byte)0;

        Drag(Tool(), 0.5, 5.5, 19.5, 5.5);

        Assert.Equal(5, _canvas.Count(p => p != Clear));
    }

    [Fact]
    public void Translucent_color_does_not_build_up_when_a_stroke_crosses_itself()
    {
        _canvas.Context.Primary = new Bgra(0, 0, 0, 100);
        var tool = Tool();
        tool.PointerDown(At(1.5, 1.5));
        tool.PointerMove(At(8.5, 1.5));
        tool.PointerMove(At(1.5, 1.5));
        tool.PointerUp(At(1.5, 1.5));

        Assert.Equal(new Bgra(0, 0, 0, 100), _canvas.Surface[4, 1]);
    }

    [Fact]
    public void Color_is_composited_over_the_layer()
    {
        _canvas.Surface[2, 2] = White;
        _canvas.Context.Primary = new Bgra(0, 0, 0, 128);
        var tool = Tool();
        tool.PointerDown(At(2.5, 2.5));
        tool.PointerUp(At(2.5, 2.5));

        Assert.Equal(new Bgra(127, 127, 127, 255), _canvas.Surface[2, 2]);
    }

    [Fact]
    public void Cancel_restores_pixels_and_ignores_later_moves()
    {
        var tool = Tool();
        tool.PointerDown(At(1.5, 1.5));
        tool.PointerMove(At(8.5, 1.5));
        tool.Cancel();
        tool.PointerMove(At(8.5, 8.5));
        tool.PointerUp(At(8.5, 8.5));

        Assert.Equal(0, _canvas.Count(p => p != Clear));
        var edit = Assert.Single(_canvas.Edits);
        Assert.False(edit.Committed);
        Assert.True(edit.Disposed);
    }

    [Fact]
    public void Long_strokes_work_across_tiles()
    {
        var canvas = new Canvas(300, 200);
        var tool = new PencilTool(canvas.Context, canvas.Begin, canvas.Coverage);

        Drag(tool, 0.5, 0.5, 299.5, 199.5);

        Assert.Equal(300, canvas.Count(p => p == Black));
    }
}
