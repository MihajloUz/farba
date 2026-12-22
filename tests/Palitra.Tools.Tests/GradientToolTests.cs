using Palitra.Core;
using Palitra.Tools.Vector;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class GradientToolTests
{
    private readonly Canvas _canvas = new(101, 101);
    private readonly GradientTool _tool;

    public GradientToolTests()
    {
        _canvas.Context.Primary = Black;
        _canvas.Context.Secondary = White;
        _tool = new GradientTool(_canvas.Context);
    }

    private static ToolInput Press(double x, double y, bool secondary = false, bool shift = false) =>
        new(x, y, secondary, false, shift, false, 1);

    private void Drag(double x0, double y0, double x1, double y1, bool secondary = false, bool shift = false)
    {
        _tool.PointerDown(Press(x0, y0, secondary, shift));
        _tool.PointerMove(Press(x1, y1, secondary, shift));
        _tool.PointerUp(Press(x1, y1, secondary, shift));
    }

    private int Gray(int x, int y)
    {
        var p = _canvas.Surface[x, y];
        Assert.Equal((p.R, p.R, (byte)255), (p.G, p.B, p.A));
        return p.R;
    }

    [Fact]
    public void Linear_runs_from_primary_to_secondary_as_one_step()
    {
        Drag(0.5, 50.5, 100.5, 50.5);

        Assert.Equal(0, Gray(0, 0));
        Assert.InRange(Gray(50, 100), 126, 129);
        Assert.Equal(255, Gray(100, 0));
        _tool.Finish();
        Assert.Equal(1, _canvas.Edits);
        _canvas.Document.History.Undo();
        Assert.Equal(101 * 101, _canvas.Count(p => p == Clear));
    }

    [Fact]
    public void Right_drag_reverses_the_colors()
    {
        Drag(0.5, 50.5, 100.5, 50.5, secondary: true);

        Assert.Equal(255, Gray(0, 0));
        Assert.Equal(0, Gray(100, 0));
    }

    // Center (50.5, 50.5), end 40 to the right. Values are the position along the gradient.
    [Theory]
    [InlineData(GradientShape.Linear, 30, 50, 0.0)]
    [InlineData(GradientShape.Reflected, 30, 50, 0.5)]
    [InlineData(GradientShape.Diamond, 60, 60, 0.5)]
    [InlineData(GradientShape.Radial, 50, 70, 0.5)]
    [InlineData(GradientShape.Conical, 50, 70, 0.5)]
    [InlineData(GradientShape.Conical, 30, 50, 1.0)]
    [InlineData(GradientShape.Spiral, 70, 50, 0.5)]
    [InlineData(GradientShape.Spiral, 50, 70, 0.75)]
    [InlineData(GradientShape.SpiralReverse, 50, 30, 0.75)]
    public void Each_shape_places_its_colors(GradientShape shape, int x, int y, double at)
    {
        _canvas.Context.GradientShape = shape;

        Drag(50.5, 50.5, 90.5, 50.5);

        Assert.InRange(Gray(x, y), at * 255 - 2, at * 255 + 2);
    }

    [Theory]
    [InlineData(GradientRepeat.None, 255)]
    [InlineData(GradientRepeat.Wrap, 64)]
    [InlineData(GradientRepeat.Mirror, 191)]
    public void Repeat_decides_what_happens_past_the_end(GradientRepeat repeat, int value)
    {
        _canvas.Context.GradientRepeat = repeat;

        Drag(0.5, 0.5, 40.5, 0.5);

        Assert.InRange(Gray(50, 0), value - 2, value + 2);
    }

    [Fact]
    public void Transparency_mode_fades_the_layer_and_keeps_its_colors()
    {
        for (int y = 0; y < 101; y++) _canvas.Surface.Row(y).Fill(Red);
        _canvas.Context.GradientChannel = GradientChannel.Transparency;

        Drag(0.5, 50.5, 100.5, 50.5);

        Assert.Equal(Red, _canvas.Surface[0, 0]);
        Assert.InRange(_canvas.Surface[50, 0].A, 126, 129);
        Assert.Equal(Red with { A = 0 }, _canvas.Surface[100, 0]);
    }

    [Fact]
    public void Nubs_move_the_ends_and_a_right_click_on_one_swaps_the_colors()
    {
        Drag(20, 50, 80, 50);

        Drag(80, 50, 80, 90);
        Assert.Equal([(20.0, 50.0), (80.0, 90.0)], _tool.Overlay!.Outline);

        _tool.PointerDown(Press(20, 50, secondary: true));
        _tool.PointerUp(Press(20, 50, secondary: true));

        Assert.Equal(255, Gray(0, 0));
    }

    [Fact]
    public void Move_handle_and_arrows_move_both_ends()
    {
        Drag(20, 20, 60, 20);
        var handle = _tool.Overlay!.Handles.Single(h => h.Kind == HandleKind.Move);

        Drag(handle.X, handle.Y, handle.X + 10, handle.Y + 5);
        _tool.Nudge(0, 10);

        Assert.Equal([(30.0, 35.0), (70.0, 35.0)], _tool.Overlay!.Outline);
    }

    [Fact]
    public void Shift_snaps_the_angle()
    {
        Drag(10, 10, 70, 13, shift: true);

        Assert.Equal(10, _tool.Overlay!.Outline[1].Y, 6);
    }

    [Fact]
    public void Selection_and_alpha_limit_and_mix_the_gradient()
    {
        for (int y = 0; y < 101; y++) _canvas.Surface.Row(y).Fill(Red);
        _canvas.Select((x, _) => x < 50 ? (byte)255 : (byte)0);
        _canvas.Context.Primary = _canvas.Context.Secondary = new Bgra(0, 0, 0, 128);

        Drag(0, 0, 100, 0);

        Assert.Equal(new Bgra(0, 0, 127, 255), _canvas.Surface[10, 10]);
        Assert.Equal(Red, _canvas.Surface[60, 10]);
    }

    [Fact]
    public void Settings_redraw_and_cancel_restores_and_a_click_does_nothing()
    {
        Drag(0.5, 50.5, 100.5, 50.5);
        _canvas.Context.Primary = Red;
        Assert.Equal(Red, _canvas.Surface[0, 0]);

        _tool.Cancel();
        _canvas.Context.Primary = Black;
        Assert.Equal(101 * 101, _canvas.Count(p => p == Clear));

        Drag(5, 5, 5, 5);
        Assert.Null(_tool.Overlay);
        Assert.Equal(0, _canvas.Edits);
    }

    // The tool blends normal mode itself for speed; it must agree with the engine.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Normal_blending_matches_the_engine_for_every_alpha(bool selected)
    {
        var under = new Bgra[101];
        for (int i = 0; i < 101; i++)
            under[i] = new Bgra((byte)(i * 2), (byte)(255 - i), 90, (byte)(i < 20 ? 0 : i < 60 ? i * 4 : 255));
        for (int y = 0; y < 101; y++) under.CopyTo(_canvas.Surface.Row(y));
        var color = new Bgra(200, 100, 7, 130);
        _canvas.Context.Primary = _canvas.Context.Secondary = color;
        if (selected) _canvas.Select((_, y) => (byte)(y * 2 + 55));

        Drag(0, 0, 100, 0);

        for (int y = 0; y < 101; y++)
            for (int x = 0; x < 101; x++)
                Assert.Equal(
                    Blending.Blend(under[x], color, BlendMode.Normal, selected ? (byte)(y * 2 + 55) : (byte)255),
                    _canvas.Surface[x, y]);
    }

    [Theory]
    [InlineData("both colors transparent")]
    [InlineData("transparency keeping everything")]
    [InlineData("the color already there")]
    [InlineData("fading an empty layer")]
    [InlineData("an edit changed back")]
    public void A_gradient_that_changes_no_pixel_leaves_no_step(string what)
    {
        if (what != "fading an empty layer")
            for (int y = 0; y < 101; y++) _canvas.Surface.Row(y).Fill(Red);
        var context = _canvas.Context;
        if (what == "both colors transparent") context.Primary = context.Secondary = default;
        if (what == "the color already there") context.Primary = context.Secondary = Red;
        if (what is "transparency keeping everything" or "fading an empty layer")
            context.GradientChannel = GradientChannel.Transparency;
        // Transparency keeps each color's alpha, so opaque first and clear second keeps all.
        if (what == "transparency keeping everything") context.Secondary = default;
        _canvas.Document.MarkSaved();

        Drag(10, 10, 90, 10);
        if (what == "an edit changed back") context.Primary = context.Secondary = Red;
        _tool.Finish();

        Assert.Equal(0, _canvas.Edits);
        Assert.False(_canvas.Document.IsDirty);
        Assert.False(_canvas.Document.History.CanUndo);
    }

    // Fully selected runs take faster loops than their partly selected neighbors.
    [Theory]
    [InlineData(GradientChannel.Color, 255)]
    [InlineData(GradientChannel.Color, 130)]
    [InlineData(GradientChannel.Transparency, 130)]
    public void Runs_of_full_partial_and_no_coverage_match_the_unselected_result(
        GradientChannel channel, int alpha)
    {
        for (int y = 0; y < 101; y++)
            for (int x = 0; x < 101; x++)
                _canvas.Surface[x, y] = new Bgra((byte)(x * 2), (byte)y, 90, (byte)(x % 30 < 5 ? 0 : x % 30 < 10 ? 99 : 255));
        var before = _canvas.Pixels();
        _canvas.Context.GradientChannel = channel;
        _canvas.Context.Primary = new Bgra(10, 200, 30, (byte)alpha);
        _canvas.Context.Secondary = new Bgra(250, 5, 100, (byte)alpha);
        Drag(0, 0, 100, 60);
        var whole = _canvas.Pixels();
        _tool.Cancel();

        static byte Cover(int x, int y) => ((x + y) % 23) switch { < 9 => 255, < 12 => 0, < 13 => 77, < 17 => 255, _ => 0 };
        _canvas.Select(Cover);
        Drag(0, 0, 100, 60);

        var selected = _canvas.Pixels();
        for (int i = 0; i < selected.Length; i++)
        {
            byte cover = Cover(i % 101, i / 101);
            if (cover == 255) Assert.Equal(whole[i], selected[i]);
            if (cover == 0) Assert.Equal(before[i], selected[i]);
        }
    }

    [Fact]
    public void A_mirrored_spiral_has_no_hard_edge_where_the_turn_starts_over()
    {
        _canvas.Context.GradientShape = GradientShape.Spiral;
        _canvas.Context.GradientRepeat = GradientRepeat.Mirror;

        Drag(50.5, 50.5, 90.5, 50.5);

        // The rows just above and below the line to the end.
        for (int x = 70; x < 101; x++) Assert.InRange(Gray(x, 49) - Gray(x, 51), -20, 20);
    }

    [Fact]
    public void A_wrapped_conical_gradient_has_no_line_opposite_the_drag()
    {
        _canvas.Context.GradientShape = GradientShape.Conical;
        _canvas.Context.GradientRepeat = GradientRepeat.Wrap;

        Drag(50.5, 50.5, 90.5, 50.5);

        // Pixel centres lie exactly on the ray to the left, where the sweep ends.
        for (int x = 0; x < 50; x++) Assert.Equal(255, Gray(x, 50));
    }
}
