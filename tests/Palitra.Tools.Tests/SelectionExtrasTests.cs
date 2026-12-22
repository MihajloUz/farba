using Palitra.Core;
using Palitra.Tools.Selecting;
using Xunit;

namespace Palitra.Tools.Tests;

public class SelectionExtrasTests
{
    private readonly Document _document = new(40, 30);
    private readonly ToolContext _context;

    public SelectionExtrasTests() => _context = new ToolContext(_document);

    private static ToolInput At(double x, double y, bool both = false, bool shift = false) =>
        new(x, y, false, false, shift, false, 1, BothButtons: both);

    private RectI Drag(ITool tool, double x0, double y0, double x1, double y1, bool shift = false)
    {
        tool.PointerDown(At(x0, y0, shift: shift));
        tool.PointerMove(At(x1, y1, shift: shift));
        tool.PointerUp(At(x1, y1, shift: shift));
        return _document.Selection.Bounds;
    }

    [Fact]
    public void Holding_both_buttons_moves_the_rectangle_and_releasing_one_resizes_again()
    {
        var tool = new RectangleSelectTool(_context);
        tool.PointerDown(At(2, 2));
        tool.PointerMove(At(8, 6));
        tool.PointerMove(At(8, 6, both: true));
        tool.PointerMove(At(18, 16, both: true));
        tool.PointerMove(At(18, 16));
        tool.PointerUp(At(20, 16));

        Assert.Equal(new RectI(12, 12, 8, 4), _document.Selection.Bounds);
    }

    [Fact]
    public void Holding_both_buttons_moves_the_lasso_path()
    {
        var tool = new LassoSelectTool(_context);
        tool.PointerDown(At(0, 0));
        tool.PointerMove(At(10, 0));
        tool.PointerMove(At(0, 10));
        tool.PointerMove(At(5, 15, both: true));

        Assert.Equal([(5, 5), (15, 5), (5, 15)], tool.Overlay!.Outline);
    }

    [Theory]
    [InlineData(34, 7, 34, 17)] // wide drag: the width decides
    [InlineData(10, 20, 36, 18)] // tall drag: the height decides
    public void Fixed_ratio_keeps_its_proportion(double x, double y, int width, int height)
    {
        _context.RectangleSizing = RectangleSizing.FixedRatio;
        _context.RectangleWidth = 2;
        _context.RectangleHeight = 1;

        var bounds = Drag(new RectangleSelectTool(_context), 0, 2, x, y);

        Assert.Equal((width, height), (bounds.Width, bounds.Height));
    }

    [Fact]
    public void Fixed_size_follows_the_pointer()
    {
        _context.RectangleSizing = RectangleSizing.FixedSize;
        _context.RectangleWidth = 6;
        _context.RectangleHeight = 4;

        Assert.Equal(new RectI(20, 9, 6, 4), Drag(new RectangleSelectTool(_context), 3, 3, 20, 9));
    }

    [Fact]
    public void Fixed_size_selects_on_a_plain_click()
    {
        _context.RectangleSizing = RectangleSizing.FixedSize;
        _context.RectangleWidth = 6;
        _context.RectangleHeight = 4;

        Assert.Equal(new RectI(3, 3, 6, 4), Drag(new RectangleSelectTool(_context), 3, 3, 3, 3));
    }

    [Fact]
    public void Ellipse_ignores_rectangle_sizing()
    {
        _context.RectangleSizing = RectangleSizing.FixedSize;

        Assert.Equal(new RectI(0, 0, 20, 10), Drag(new EllipseSelectTool(_context), 0, 0, 20, 10));
    }
}
