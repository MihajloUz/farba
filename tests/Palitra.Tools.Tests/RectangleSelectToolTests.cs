using Palitra.Core;
using Palitra.Tools.Selecting;
using Xunit;

namespace Palitra.Tools.Tests;

public class RectangleSelectToolTests
{
    private readonly Document _document = new(20, 10);
    private readonly ToolContext _context;
    private readonly RectangleSelectTool _tool;

    public RectangleSelectToolTests()
    {
        _context = new ToolContext(_document);
        _tool = new RectangleSelectTool(_context);
    }

    private static ToolInput At(
        double x, double y, bool secondary = false, bool ctrl = false, bool shift = false, bool alt = false) =>
        new(x, y, secondary, ctrl, shift, alt, 1);

    private void Drag(double x0, double y0, double x1, double y1,
        bool secondary = false, bool ctrl = false, bool shift = false, bool alt = false)
    {
        _tool.PointerDown(At(x0, y0, secondary, ctrl, shift, alt));
        _tool.PointerMove(At(x1, y1, secondary, ctrl, shift, alt));
        _tool.PointerUp(At(x1, y1, secondary, ctrl, shift, alt));
    }

    private bool Selected(int x, int y) => !_document.Selection.IsEmpty && _document.Selection.Coverage(x, y) == 255;

    [Fact]
    public void Drag_selects_the_rectangle_in_either_direction()
    {
        Drag(8, 6, 2, 1);

        Assert.Equal(new RectI(2, 1, 6, 5), _document.Selection.Bounds);
        Assert.True(Selected(2, 1));
        Assert.True(Selected(7, 5));
    }

    [Fact]
    public void Corners_snap_to_the_nearest_pixel_edge()
    {
        Drag(1.6, 1.4, 5.4, 4.6);

        Assert.Equal(new RectI(2, 1, 3, 4), _document.Selection.Bounds);
    }

    [Fact]
    public void Drag_past_the_canvas_is_clipped()
    {
        Drag(-30, -30, 100, 100);

        Assert.Equal(new RectI(0, 0, 20, 10), _document.Selection.Bounds);
    }

    [Fact]
    public void Shift_makes_a_square()
    {
        Drag(2, 1, 8, 3, shift: true);

        Assert.Equal(new RectI(2, 1, 6, 6), _document.Selection.Bounds);
    }

    [Theory]
    [InlineData(true, false, false, true, true, true)]   // Ctrl: add
    [InlineData(false, true, false, true, false, false)] // Alt: subtract
    [InlineData(true, false, true, true, false, true)]   // Ctrl+right: overlap removed
    [InlineData(false, true, true, false, true, false)]  // Alt+right: intersect
    public void Modifiers_pick_the_combine_mode(
        bool ctrl, bool alt, bool secondary, bool first, bool overlap, bool second)
    {
        Drag(0, 0, 10, 5);

        Drag(5, 0, 15, 5, secondary: secondary, ctrl: ctrl, alt: alt);

        Assert.Equal(first, Selected(2, 2));
        Assert.Equal(overlap, Selected(7, 2));
        Assert.Equal(second, Selected(12, 2));
    }

    [Fact]
    public void Without_modifiers_the_tool_bar_mode_applies()
    {
        Drag(0, 0, 4, 4);
        _context.CombineMode = CombineMode.Add;

        Drag(10, 0, 14, 4);

        Assert.True(Selected(2, 2));
        Assert.True(Selected(12, 2));
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(-5, 5)]
    public void Click_deselects(double x, double y)
    {
        Drag(0, 0, 4, 4);

        Drag(x, y, x, y);

        Assert.True(_document.Selection.IsEmpty);
    }

    [Fact]
    public void Click_in_add_mode_adds_no_history()
    {
        Drag(0, 0, 4, 4);

        Drag(9, 9, 9, 9, ctrl: true);

        Assert.Single(_document.History.Entries);
    }

    [Fact]
    public void Overlay_follows_the_drag_and_the_document_changes_only_on_release()
    {
        Assert.Null(_tool.Overlay);

        _tool.PointerDown(At(2, 1));
        _tool.PointerMove(At(8, 6));

        Assert.Equal([(2, 1), (8, 1), (8, 6), (2, 6)], _tool.Overlay!.Outline);
        Assert.Empty(_document.History.Entries);
        Assert.True(_document.Selection.IsEmpty);

        _tool.PointerUp(At(8, 6));

        Assert.Null(_tool.Overlay);
        Assert.Single(_document.History.Entries);
    }

    [Fact]
    public void Undo_removes_the_selection()
    {
        Drag(2, 1, 8, 6);

        _document.History.Undo();

        Assert.True(_document.Selection.IsEmpty);
    }

    [Fact]
    public void Cancel_drops_the_drag()
    {
        _tool.PointerDown(At(2, 1));
        _tool.PointerMove(At(8, 6));

        _tool.Cancel();
        _tool.PointerMove(At(9, 9));
        _tool.PointerUp(At(9, 9));

        Assert.Null(_tool.Overlay);
        Assert.Empty(_document.History.Entries);
    }

    [Fact]
    public void Finish_applies_the_drag_once()
    {
        _tool.PointerDown(At(2, 1));
        _tool.PointerMove(At(8, 6));

        _tool.Finish();
        _tool.PointerUp(At(9, 9));

        Assert.Equal(new RectI(2, 1, 6, 5), _document.Selection.Bounds);
        Assert.Single(_document.History.Entries);
    }
}
