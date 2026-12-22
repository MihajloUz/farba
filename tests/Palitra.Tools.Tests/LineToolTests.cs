using Palitra.Core;
using Palitra.Tools.Vector;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class LineToolTests
{
    private readonly Canvas _canvas = new(100, 80);
    private readonly LineTool _tool;

    public LineToolTests()
    {
        _canvas.Context.Antialias = false;
        _canvas.Context.BrushSize = 4;
        _tool = new LineTool(_canvas.Context);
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

    private bool Painted(int x, int y) => _canvas.Surface[x, y] != Clear;

    private ToolHandle Nub(int index) => _tool.Overlay!.Handles.Where(h => h.Kind == HandleKind.Point).ElementAt(index);

    [Fact]
    public void Drag_draws_a_live_line_with_four_nubs()
    {
        Drag(10, 20, 70, 20);

        Assert.True(Painted(10, 20));
        Assert.True(Painted(69, 19));
        Assert.False(Painted(40, 26));
        Assert.Equal([10, 30, 50, 70], Enumerable.Range(0, 4).Select(i => Nub(i).X));
        Assert.Single(_tool.Overlay!.Handles, h => h.Kind == HandleKind.Move);
        Assert.Equal(0, _canvas.Edits);

        _tool.Finish();

        Assert.Equal(1, _canvas.Edits);
        Assert.Null(_tool.Overlay);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_drag_button_picks_the_color(bool secondary)
    {
        Drag(10, 20, 70, 20, secondary);

        Assert.Equal(secondary ? Red : Black, _canvas.Surface[40, 20]);
    }

    [Fact]
    public void Shift_snaps_to_fifteen_degrees()
    {
        Drag(10, 20, 70, 23, shift: true);

        Assert.Equal(20, Nub(3).Y, 6);
    }

    [Fact]
    public void Alt_draws_from_the_middle()
    {
        Drag(50, 40, 70, 40, alt: true);

        Assert.Equal((30.0, 70.0), (Nub(0).X, Nub(3).X));
    }

    [Theory]
    [InlineData(CurveType.Spline, true)]
    [InlineData(CurveType.Bezier, false)]
    public void Dragging_a_nub_bends_the_line(CurveType type, bool passesThrough)
    {
        _canvas.Context.CurveType = type;
        Drag(10, 40, 70, 40);

        Drag(30, 40, 30, 10);

        Assert.Equal((30.0, 10.0), (Nub(1).X, Nub(1).Y));
        Assert.Equal(passesThrough, Painted(30, 10));
        Assert.False(Painted(30, 40));
        // A slanted end leaves some pixels beside the end point empty.
        bool Around(int x, int y) => Enumerable.Range(-2, 5).Any(d => Painted(x, y + d));
        Assert.True(Around(11, 40));
        Assert.True(Around(68, 40));
    }

    [Fact]
    public void Move_handle_and_arrows_move_the_whole_line()
    {
        Drag(10, 20, 50, 20);
        var handle = _tool.Overlay!.Handles.Single(h => h.Kind == HandleKind.Move);

        Drag(handle.X, handle.Y, handle.X + 10, handle.Y + 20);
        Assert.True(_tool.Nudge(5, 0));

        Assert.Equal((25.0, 40.0), (Nub(0).X, Nub(0).Y));
        Assert.True(Painted(40, 40));
        Assert.False(Painted(12, 20));
    }

    [Fact]
    public void Right_drag_rotates_about_the_middle()
    {
        Drag(30, 40, 70, 40);

        _tool.PointerDown(Press(75, 40, secondary: true));
        _tool.PointerUp(Press(50, 65, secondary: true, shift: true));

        Assert.Equal((50.0, 20.0), (Math.Round(Nub(0).X), Math.Round(Nub(0).Y)));
        Assert.Equal(90, _tool.Angle!.Value, 3);
    }

    [Theory]
    [InlineData(LineCap.Flat, false, false)]
    [InlineData(LineCap.Round, true, false)]
    [InlineData(LineCap.Arrow, false, true)]
    [InlineData(LineCap.FilledArrow, false, true)]
    public void Caps_shape_the_ends(LineCap cap, bool beyond, bool wide)
    {
        _canvas.Context.BrushSize = 6;
        _canvas.Context.EndCap = cap;

        Drag(10, 40, 70, 40);

        Assert.Equal(beyond, Painted(71, 40));
        // Arrow heads reach well above the line a little back from the tip.
        Assert.Equal(wide, Enumerable.Range(52, 18).Any(x => Painted(x, 32)));
        Assert.DoesNotContain(Enumerable.Range(10, 20), x => Painted(x, 32));
    }

    [Fact]
    public void Dashes_leave_gaps_and_settings_redraw_the_line()
    {
        Drag(10, 20, 90, 20);

        _canvas.Context.LineDash = LineDash.Dot;

        var row = Enumerable.Range(10, 80).Select(x => Painted(x, 20)).ToList();
        Assert.Contains(true, row);
        Assert.Contains(false, row);
    }

    [Fact]
    public void Pressing_away_commits_and_starts_the_next_line()
    {
        Drag(10, 10, 40, 10);

        Drag(10, 60, 40, 60);

        Assert.Equal(1, _canvas.Edits);
        Assert.True(Painted(20, 10));
        Assert.True(Painted(20, 60));
    }

    [Fact]
    public void Cancel_restores_and_a_click_draws_nothing()
    {
        Drag(10, 20, 70, 20);
        _tool.Cancel();
        Assert.Equal(0, _canvas.Count(p => p != Clear));

        Drag(30, 30, 30, 30);

        Assert.Null(_tool.Overlay);
        Assert.Equal(0, _canvas.Edits);
    }

    public static TheoryData<double, double> ShortLines
    {
        get
        {
            var data = new TheoryData<double, double>();
            foreach (double zoom in new[] { 0.25, 1, 4 })
                foreach (double screenLength in new[] { 4.0, 14, 20, 23 })
                    data.Add(zoom, screenLength);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(ShortLines))]
    public void Either_end_of_a_short_line_can_be_dragged(double imagePixelsPerScreenPixel, double screenLength)
    {
        _canvas.Context.ImagePixelsPerScreenPixel = imagePixelsPerScreenPixel;
        double length = screenLength * imagePixelsPerScreenPixel;

        foreach (var (dx, dy) in new[] { (1.0, 0.0), (-0.707, -0.707), (0.707, 0.707) })
            foreach (int end in new[] { 0, 3 })
            {
                _tool.Cancel();
                Drag(50, 40, 50 + dx * Math.Max(length, 2), 40 + dy * Math.Max(length, 2));
                var before = Enumerable.Range(0, 4).Select(Nub).ToArray();

                Drag(before[end].X, before[end].Y, before[end].X, before[end].Y + 9);

                for (int i = 0; i < 4; i++)
                    Assert.Equal(before[i].Y + (i == end ? 9 : 0), Nub(i).Y, 6);
            }
    }

    [Theory]
    [MemberData(nameof(ShortLines))]
    public void Move_handle_stays_clear_of_every_nub(double imagePixelsPerScreenPixel, double screenLength)
    {
        _canvas.Context.ImagePixelsPerScreenPixel = imagePixelsPerScreenPixel;
        double length = Math.Max(screenLength * imagePixelsPerScreenPixel, 2);

        foreach (var (dx, dy) in new[] { (1.0, 0.0), (-0.707, -0.707), (0.707, 0.707), (0, -1) })
        {
            _tool.Cancel();
            Drag(50, 40, 50 + dx * length, 40 + dy * length);
            var handle = _tool.Overlay!.Handles.Single(h => h.Kind == HandleKind.Move);

            for (int i = 0; i < 4; i++)
                Assert.True(
                    Math.Max(Math.Abs(Nub(i).X - handle.X), Math.Abs(Nub(i).Y - handle.Y))
                        > 16 * imagePixelsPerScreenPixel - 1e-6,
                    $"handle covers nub {i} going ({dx}, {dy})");
        }
    }
}
