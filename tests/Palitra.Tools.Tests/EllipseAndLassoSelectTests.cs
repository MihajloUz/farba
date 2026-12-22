using Palitra.Core;
using Palitra.Tools.Selecting;
using Xunit;

namespace Palitra.Tools.Tests;

public class EllipseAndLassoSelectTests
{
    private readonly Document _document = new(40, 30);
    private readonly ToolContext _context;

    public EllipseAndLassoSelectTests() => _context = new ToolContext(_document);

    private static ToolInput At(double x, double y, bool shift = false) =>
        new(x, y, false, false, shift, false, 1);

    private static void Draw(ITool tool, bool shift, params (double X, double Y)[] path)
    {
        tool.PointerDown(At(path[0].X, path[0].Y, shift));
        foreach (var (x, y) in path[1..]) tool.PointerMove(At(x, y, shift));
        tool.PointerUp(At(path[^1].X, path[^1].Y, shift));
    }

    private byte Coverage(int x, int y) => _document.Selection.Coverage(x, y);

    [Fact]
    public void Ellipse_fills_its_box_but_not_the_corners()
    {
        Draw(new EllipseSelectTool(_context), false, (2, 2), (22, 12));

        Assert.Equal(new RectI(2, 2, 20, 10), _document.Selection.Bounds);
        Assert.Equal(255, Coverage(12, 7));
        Assert.Equal(0, Coverage(2, 2));
        Assert.Equal(0, Coverage(21, 11));
        double area = 0;
        for (int y = 0; y < 30; y++)
            for (int x = 0; x < 40; x++)
                area += Coverage(x, y) / 255.0;
        Assert.InRange(area, Math.PI * 10 * 5 * 0.98, Math.PI * 10 * 5 * 1.02);
    }

    [Fact]
    public void Shift_makes_a_circle()
    {
        Draw(new EllipseSelectTool(_context), true, (2, 2), (22, 8));

        Assert.Equal(new RectI(2, 2, 20, 20), _document.Selection.Bounds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Selection_antialiasing_controls_partial_pixels(bool antialias)
    {
        _context.SelectionAntialias = antialias;

        Draw(new EllipseSelectTool(_context), false, (2, 2), (22, 12));

        bool partial = false;
        for (int y = 0; y < 30; y++)
            for (int x = 0; x < 40; x++)
                partial |= Coverage(x, y) is > 0 and < 255;
        Assert.Equal(antialias, partial);
    }

    [Fact]
    public void Lasso_selects_the_drawn_shape_and_closes_it()
    {
        // A right triangle; the side back to the start is never drawn.
        Draw(new LassoSelectTool(_context), false, (0, 0), (20, 0), (0, 20));

        Assert.Equal(255, Coverage(3, 3));
        Assert.Equal(0, Coverage(15, 15));
        Assert.Equal(255, Coverage(17, 0));
    }

    [Fact]
    public void Lasso_overlay_is_the_path_so_far()
    {
        var tool = new LassoSelectTool(_context);
        tool.PointerDown(At(1, 1));
        tool.PointerMove(At(9, 1));
        tool.PointerMove(At(9.2, 1.1)); // closer than a pixel: not worth a point
        tool.PointerMove(At(9, 9));

        Assert.Equal([(1, 1), (9, 1), (9, 9)], tool.Overlay!.Outline);
    }

    [Fact]
    public void Lasso_click_deselects()
    {
        Draw(new LassoSelectTool(_context), false, (0, 0), (20, 0), (0, 20));

        Draw(new LassoSelectTool(_context), false, (5, 5));

        Assert.True(_document.Selection.IsEmpty);
    }
}
