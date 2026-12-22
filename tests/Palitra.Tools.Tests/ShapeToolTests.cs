using Palitra.Core;
using Palitra.Tools.Vector;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class ShapeToolTests
{
    private readonly Canvas _canvas = new(80, 60);
    private readonly ShapeTool _tool;

    public ShapeToolTests()
    {
        _canvas.Context.ShapeStyle = ShapeStyle.Filled;
        _canvas.Context.Antialias = false;
        _canvas.Context.BrushSize = 2;
        _tool = new ShapeTool(_canvas.Context);
    }

    private static ToolInput Press(double x, double y, bool secondary = false, bool shift = false, bool alt = false) =>
        new(x, y, secondary, false, shift, alt, 1);

    private void Drag(double x0, double y0, double x1, double y1,
        bool secondary = false, bool shift = false, bool alt = false)
    {
        _tool.PointerDown(Press(x0, y0, secondary, shift, alt));
        _tool.PointerMove(Press(x1, y1, secondary, shift, alt));
        _tool.PointerUp(Press(x1, y1, secondary, shift, alt));
    }

    /// <summary>The rectangle around everything painted.</summary>
    private RectI Painted()
    {
        int left = 80, top = 60, right = 0, bottom = 0;
        for (int y = 0; y < 60; y++)
            for (int x = 0; x < 80; x++)
                if (_canvas.Surface[x, y] != Clear)
                    (left, top, right, bottom) =
                        (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
        return right == 0 ? default : new RectI(left, top, right - left, bottom - top);
    }

    [Fact]
    public void Drag_draws_a_live_shape_that_finish_makes_one_step()
    {
        Drag(10, 10, 30, 20);

        Assert.Equal(new RectI(10, 10, 20, 10), Painted());
        Assert.Equal(Black, _canvas.Surface[20, 15]);
        Assert.True(_tool.HasLiveEdit);
        Assert.Equal(0, _canvas.Edits);

        _tool.Finish();

        Assert.Equal(1, _canvas.Edits);
        Assert.False(_tool.HasLiveEdit);
        Assert.Null(_tool.Overlay);
        _canvas.Document.History.Undo();
        Assert.Equal(default, Painted());
    }

    [Fact]
    public void Cancel_restores_every_pixel()
    {
        for (int y = 0; y < 60; y++) _canvas.Surface.Row(y).Fill(White);
        var before = _canvas.Pixels();
        Drag(10, 10, 70, 50);

        _tool.Cancel();
        _canvas.Context.Primary = Red;

        Assert.Equal(before, _canvas.Pixels());
        Assert.Equal(0, _canvas.Edits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_drag_button_picks_the_color(bool secondary)
    {
        Drag(10, 10, 30, 20, secondary: secondary);

        Assert.Equal(secondary ? Red : Black, _canvas.Surface[20, 15]);
    }

    [Fact]
    public void Outline_is_centered_on_the_edge_and_leaves_the_middle()
    {
        _canvas.Context.ShapeStyle = ShapeStyle.Outline;
        _canvas.Context.BrushSize = 4;

        Drag(10, 10, 50, 40);

        Assert.Equal(new RectI(8, 8, 44, 34), Painted());
        Assert.Equal(Clear, _canvas.Surface[30, 25]);
    }

    [Fact]
    public void Both_fills_with_the_other_color()
    {
        _canvas.Context.ShapeStyle = ShapeStyle.Both;

        Drag(10, 10, 50, 40);

        Assert.Equal(Black, _canvas.Surface[9, 25]);
        Assert.Equal(Red, _canvas.Surface[30, 25]);
    }

    [Theory]
    [InlineData(true, false, 10, 10, 20, 20)]
    [InlineData(false, true, 0, 0, 20, 20)]
    public void Shift_keeps_it_square_and_alt_draws_from_the_middle(
        bool shift, bool alt, int x, int y, int width, int height)
    {
        if (alt) Drag(10, 10, 20, 20, alt: true);
        else Drag(10, 10, 30, 18, shift: shift);

        Assert.Equal(new RectI(x, y, width, height), Painted());
    }

    [Fact]
    public void A_click_draws_nothing()
    {
        Drag(10, 10, 10, 10);
        _tool.Finish();

        Assert.Equal(default, Painted());
        Assert.Equal(0, _canvas.Edits);
    }

    [Fact]
    public void Corner_handle_resizes_the_live_shape()
    {
        Drag(10, 10, 30, 20);

        Drag(30, 20, 50, 40);

        Assert.Equal(new RectI(10, 10, 40, 30), Painted());
        Drag(50, 40, 20, 15);
        Assert.Equal(new RectI(10, 10, 10, 5), Painted());
    }

    [Fact]
    public void Dragging_inside_or_nudging_moves_it()
    {
        Drag(10, 10, 40, 30);

        Drag(20, 15, 30, 25);
        Assert.Equal(new RectI(20, 20, 30, 20), Painted());

        Assert.True(_tool.Nudge(-5, 0));
        Assert.Equal(new RectI(15, 20, 30, 20), Painted());
        _tool.Finish();
        Assert.Equal(1, _canvas.Edits);
        Assert.False(_tool.Nudge(1, 0));
    }

    [Fact]
    public void Right_drag_rotates()
    {
        Drag(20, 20, 40, 30); // 20 by 10 around (30, 25)

        _tool.PointerDown(Press(42, 25, secondary: true));
        _tool.PointerMove(Press(30, 37, secondary: true, shift: true));
        _tool.PointerUp(Press(30, 37, secondary: true, shift: true));

        Assert.Equal(new RectI(25, 15, 10, 20), Painted());
        Assert.Equal(90, _tool.Angle!.Value, 3);
    }

    [Fact]
    public void Arrows_during_a_right_drag_rotate()
    {
        Drag(20, 20, 40, 30);
        _tool.PointerDown(Press(42, 25, secondary: true));

        _tool.Nudge(10, 0);

        Assert.Equal(10, _tool.Angle!.Value, 3);
    }

    [Fact]
    public void Pressing_far_away_commits_and_starts_the_next_shape()
    {
        Drag(5, 5, 15, 15);

        Drag(60, 40, 70, 50);

        Assert.Equal(1, _canvas.Edits);
        _tool.Finish();
        Assert.Equal(2, _canvas.Edits);
        Assert.Equal(Black, _canvas.Surface[10, 10]);
        Assert.Equal(Black, _canvas.Surface[65, 45]);
    }

    [Fact]
    public void Settings_and_colors_redraw_the_live_shape()
    {
        Drag(10, 10, 50, 40);

        _canvas.Context.ShapeKind = ShapeKind.Ellipse;
        _canvas.Context.Primary = Red;

        Assert.Equal(Clear, _canvas.Surface[10, 10]);
        Assert.Equal(Red, _canvas.Surface[30, 25]);
    }

    [Fact]
    public void Drawing_stays_inside_the_selection()
    {
        _canvas.Select((x, _) => x < 20 ? (byte)255 : (byte)0);

        Drag(10, 10, 50, 40);

        Assert.Equal(new RectI(10, 10, 10, 30), Painted());
    }

    [Fact]
    public void Dashes_leave_gaps()
    {
        _canvas.Context.ShapeStyle = ShapeStyle.Outline;
        _canvas.Context.LineDash = LineDash.Dash;

        Drag(10, 10, 70, 50);

        var top = Enumerable.Range(10, 60).Select(x => _canvas.Surface[x, 10]).ToArray();
        Assert.Contains(Black, top);
        Assert.Contains(Clear, top);
    }

    [Fact]
    public void Antialiasing_gives_soft_edges()
    {
        _canvas.Context.Antialias = true;
        _canvas.Context.ShapeKind = ShapeKind.Ellipse;

        Drag(10, 10, 50, 40);

        Assert.True(_canvas.Count(p => p.A is > 0 and < 255) > 0);
    }

    public static TheoryData<ShapeKind> Kinds => [.. Enum.GetValues<ShapeKind>()];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_preset_spans_the_dragged_box(ShapeKind kind)
    {
        _canvas.Context.ShapeKind = kind;

        Drag(10, 5, 60, 55);

        var painted = Painted();
        Assert.InRange(painted.X, 10, 11);
        Assert.InRange(painted.Y, 5, 6);
        Assert.InRange(painted.X + painted.Width, 59, 60);
        Assert.InRange(painted.Y + painted.Height, 54, 55);
    }
}
