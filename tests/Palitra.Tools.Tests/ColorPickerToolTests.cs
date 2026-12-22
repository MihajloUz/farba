using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class ColorPickerToolTests
{
    private static readonly Bgra Green = new(0, 255, 0, 255);
    private static readonly Bgra Blue = new(255, 0, 0, 128);

    private readonly ToolContext _context = new(new Document(20, 10));
    private readonly List<RectI> _rendered = [];

    public ColorPickerToolTests()
    {
        var layer = _context.Document.Layers[0].Surface;
        layer[2, 2] = Green;
        layer[3, 2] = Blue;
    }

    private ColorPickerTool Tool() => new(_context, area =>
    {
        _rendered.Add(area);
        var pixel = new Surface(area.Width, area.Height);
        pixel[0, 0] = Red;
        return pixel;
    });

    [Fact]
    public void Left_click_sets_the_primary_color()
    {
        Tool().PointerDown(At(2.7, 2.2));

        Assert.Equal(Green, _context.Primary);
        Assert.Equal(White, _context.Secondary);
    }

    [Fact]
    public void Right_click_sets_the_secondary_color_with_its_alpha()
    {
        Tool().PointerDown(At(3.5, 2.5, secondary: true));

        Assert.Equal(Blue, _context.Secondary);
        Assert.Equal(Black, _context.Primary);
    }

    [Fact]
    public void Dragging_keeps_picking_until_release()
    {
        var tool = Tool();
        tool.PointerDown(At(2.5, 2.5));
        tool.PointerMove(At(3.5, 2.5));
        Assert.Equal(Blue, _context.Primary);

        tool.PointerUp(At(3.5, 2.5));
        tool.PointerMove(At(2.5, 2.5));

        Assert.Equal(Blue, _context.Primary);
    }

    [Fact]
    public void Click_outside_the_canvas_changes_nothing()
    {
        Tool().PointerDown(At(-0.5, 2));

        Assert.Equal(Black, _context.Primary);
    }

    [Theory]
    [InlineData(true, SampleSource.Layer)]
    [InlineData(false, SampleSource.Image)]
    public void Ctrl_or_the_image_setting_samples_the_composite(bool ctrl, SampleSource source)
    {
        _context.SampleSource = source;

        Tool().PointerDown(At(2.5, 2.5, ctrl: ctrl));

        Assert.Equal(Red, _context.Primary);
        Assert.Equal(new RectI(2, 2, 1, 1), Assert.Single(_rendered));
    }
}
