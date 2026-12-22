using Palitra.Core;
using Palitra.Tools.Moving;
using Xunit;
using static Palitra.Tools.Tests.MoveHelpers;

namespace Palitra.Tools.Tests;

public class MovePixelsToolTests
{
    private static Bgra Color(int x, int y) => new((byte)(x * 7), (byte)(y * 11), (byte)(x + y), 255);

    /// <summary>A 40x40 canvas where every pixel differs.</summary>
    private static (Document, MovePixelsTool) Setup(bool select = true, Resampling resampling = Resampling.Bilinear)
    {
        var d = new Document(40, 40);
        for (int y = 0; y < 40; y++)
            for (int x = 0; x < 40; x++)
                d.Layers[0].Surface[x, y] = Color(x, y);
        if (select) d.SelectBox(10, 10, 8, 8);
        return (d, new MovePixelsTool(new ToolContext(d) { MoveResampling = resampling }));
    }

    private static Surface Layer(Document d) => d.Layers[d.ActiveLayerIndex].Surface;

    [Fact]
    public void Moving_takes_the_pixels_and_the_selection_and_undo_restores_both()
    {
        var (d, tool) = Setup();
        var before = Snapshot(Layer(d));
        int entries = d.History.Entries.Count;

        tool.Drag((12, 12), (22, 17));
        tool.Finish();

        Assert.Equal("move-pixels", tool.Id);
        Assert.Equal(new RectI(20, 15, 8, 8), d.Selection.Bounds);
        Assert.Equal(Color(10, 10), Layer(d)[20, 15]);
        Assert.Equal(Color(17, 17), Layer(d)[27, 22]);
        Assert.Equal(default, Layer(d)[10, 10]);
        Assert.Equal(Color(9, 10), Layer(d)[9, 10]);
        Assert.Equal(entries + 1, d.History.Entries.Count);

        d.History.Undo();
        Assert.Equal(before, Snapshot(Layer(d)));
        Assert.Equal(new RectI(10, 10, 8, 8), d.Selection.Bounds);
        d.History.Redo();
        Assert.Equal(Color(10, 10), Layer(d)[20, 15]);
    }

    [Fact]
    public void The_pixels_follow_the_pointer_before_release()
    {
        var (d, tool) = Setup();
        tool.PointerDown(At(12, 12));
        tool.PointerMove(At(32, 12));
        Assert.Equal(Color(10, 10), Layer(d)[30, 10]);
        tool.PointerMove(At(12, 32));
        Assert.Equal(Color(30, 10), Layer(d)[30, 10]);
        Assert.Equal(Color(10, 10), Layer(d)[10, 30]);
    }

    [Fact]
    public void Ctrl_leaves_the_original_in_place()
    {
        var (d, tool) = Setup();
        tool.Drag((12, 12), (32, 12), ctrl: true);
        tool.Drag((32, 12), (32, 32));
        tool.Finish();

        Assert.Equal(Color(10, 10), Layer(d)[10, 10]);
        Assert.Equal(Color(10, 10), Layer(d)[30, 30]);
        Assert.Equal(Color(30, 10), Layer(d)[30, 10]);
    }

    [Fact]
    public void A_ctrl_click_does_not_turn_a_later_move_into_a_copy()
    {
        var (d, tool) = Setup();
        tool.PointerDown(At(12, 12, ctrl: true));
        tool.PointerUp(At(12, 12, ctrl: true));
        tool.Drag((12, 12), (32, 12));
        tool.Finish();

        Assert.Equal(default, Layer(d)[10, 10]);
        Assert.Equal(Color(10, 10), Layer(d)[30, 10]);
    }

    [Fact]
    public void A_ctrl_drag_that_ends_where_it_began_does_not_copy_later()
    {
        var (d, tool) = Setup();
        tool.Drag((12, 12), (32, 12));
        tool.PointerDown(At(32, 12, ctrl: true));
        tool.PointerMove(At(32, 32, ctrl: true));
        tool.PointerUp(At(32, 12, ctrl: true));
        tool.Finish();

        Assert.Equal(default, Layer(d)[10, 10]);
        Assert.Equal(Color(10, 10), Layer(d)[30, 10]);
    }

    [Fact]
    public void Cancel_restores_pixels_and_selection_exactly()
    {
        var (d, tool) = Setup();
        var before = Snapshot(Layer(d));
        tool.Drag((12, 12), (28, 28));
        tool.Drag((18, 18), (20, 40), secondary: true);
        tool.Cancel();

        Assert.Equal(before, Snapshot(Layer(d)));
        Assert.Equal(new RectI(10, 10, 8, 8), d.Selection.Bounds);
        Assert.False(tool.HasLiveEdit);
    }

    [Fact]
    public void Pixels_moved_off_the_canvas_come_back_during_the_same_edit()
    {
        var (d, tool) = Setup();
        var before = Snapshot(Layer(d));
        tool.Nudge(-100, 0);
        Assert.True(d.Selection.IsEmpty);
        Assert.Equal(default, Layer(d)[10, 10]);
        tool.Nudge(100, 0);

        Assert.Equal(before, Snapshot(Layer(d)));
        Assert.Equal(new RectI(10, 10, 8, 8), d.Selection.Bounds);
    }

    [Fact]
    public void Returning_to_the_start_adds_no_entry_and_changes_nothing()
    {
        var (d, tool) = Setup();
        var before = Snapshot(Layer(d));
        int entries = d.History.Entries.Count;
        tool.Drag((12, 12), (28, 28), ctrl: true);
        tool.Drag((28, 28), (12, 12));
        tool.Finish();

        Assert.Equal(before, Snapshot(Layer(d)));
        Assert.Equal(entries, d.History.Entries.Count);
    }

    [Fact]
    public void Without_a_selection_the_whole_layer_moves()
    {
        var (d, tool) = Setup(select: false);
        tool.Nudge(5, 0);
        tool.Finish();

        Assert.Equal(Color(0, 0), Layer(d)[5, 0]);
        Assert.Equal(default, Layer(d)[4, 0]);
        Assert.Equal(new RectI(5, 0, 35, 40), d.Selection.Bounds);
        d.History.Undo();
        Assert.True(d.Selection.IsEmpty);
        Assert.Equal(Color(0, 0), Layer(d)[0, 0]);
    }

    [Fact]
    public void A_whole_layer_brought_back_shows_no_selection()
    {
        var (d, tool) = Setup(select: false);
        var before = Snapshot(Layer(d));

        tool.Drag((12, 12), (17, 15));
        tool.Drag((17, 15), (12, 12));

        Assert.True(tool.HasLiveEdit);
        Assert.True(d.Selection.IsEmpty);
        Assert.Equal(before, Snapshot(Layer(d)));
        tool.Nudge(2, 0);
        Assert.Equal(new RectI(2, 0, 38, 40), d.Selection.Bounds);
    }

    [Fact]
    public void Dragging_the_middle_marker_moves_the_rotation_center_and_no_pixels()
    {
        var (d, tool) = Setup();
        tool.Drag((14, 14), (10, 10));
        Assert.False(tool.HasLiveEdit);
        Assert.Equal(new RectI(10, 10, 8, 8), d.Selection.Bounds);
    }

    [Theory]
    [InlineData(3, 2, false)]
    [InlineData(-7, 0, false)]
    [InlineData(0, -5, true)]
    [InlineData(12, 9, false)]
    public void A_plain_move_over_translucent_pixels_blends_like_one_layer_over_another(int dx, int dy, bool copy)
    {
        var d = new Document(40, 40);
        for (int y = 0; y < 40; y++)
            for (int x = 0; x < 40; x++)
                d.Layers[0].Surface[x, y] = Color(x, y) with { A = (byte)(x * 6 + 1) };
        var original = d.Layers[0].Surface.Clone();
        d.SelectBox(10, 10, 16, 16);
        var tool = new MovePixelsTool(new ToolContext(d));

        tool.PointerDown(At(13, 13, ctrl: copy));
        tool.PointerUp(At(13 + dx, 13 + dy, ctrl: copy));

        static bool Inside(int x, int y) => x is >= 10 and < 26 && y is >= 10 and < 26;
        for (int y = 0; y < 40; y++)
            for (int x = 0; x < 40; x++)
            {
                var expected = !copy && Inside(x, y) ? default : original[x, y];
                if (Inside(x - dx, y - dy))
                    expected = Blending.Blend(expected, original[x - dx, y - dy], BlendMode.Normal, 255);
                Assert.Equal(expected, d.Layers[0].Surface[x, y]);
            }
    }

    [Fact]
    public void Only_the_active_layer_moves()
    {
        var (d, tool) = Setup();
        d.DuplicateLayer(0);
        var bottom = Snapshot(d.Layers[0].Surface);
        tool.Nudge(5, 5);
        tool.Finish();
        Assert.Equal(bottom, Snapshot(d.Layers[0].Surface));
    }

    [Fact]
    public void A_half_turn_maps_each_pixel_exactly()
    {
        var (d, tool) = Setup();
        tool.Drag((18, 14), (10, 14), secondary: true);
        Assert.Equal(180, Math.Abs(tool.Angle!.Value), 3);
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                Assert.Equal(Color(17 - x, 17 - y), Layer(d)[10 + x, 10 + y]);
    }

    [Fact]
    public void Dragging_a_side_past_the_other_mirrors_the_pixels()
    {
        var (d, tool) = Setup();
        tool.Drag((18, 14), (2, 14));
        for (int x = 0; x < 8; x++) Assert.Equal(Color(17 - x, 12), Layer(d)[2 + x, 12]);
    }

    [Theory]
    [InlineData(Resampling.Nearest)]
    [InlineData(Resampling.Bilinear)]
    [InlineData(Resampling.Bicubic)]
    public void Each_change_starts_from_the_original_pixels(Resampling resampling)
    {
        var (steps, stepTool) = Setup(resampling: resampling);
        var (direct, directTool) = Setup(resampling: resampling);

        // Shrink to a quarter, then grow to double size.
        stepTool.Drag((18, 18), (12, 12));
        stepTool.Drag((12, 12), (26, 26));
        directTool.Drag((18, 18), (26, 26));

        Assert.Equal(Snapshot(Layer(direct)), Snapshot(Layer(steps)));
        Assert.Equal(direct.Selection.Bounds, steps.Selection.Bounds);
    }

    [Fact]
    public void Scaling_up_keeps_flat_color_solid_to_the_edge()
    {
        var d = new Document(40, 40);
        var red = new Bgra(0, 0, 255, 255);
        for (int y = 4; y < 8; y++) d.Layers[0].Surface.Row(y).Slice(4, 4).Fill(red);
        d.SelectBox(4, 4, 4, 4);
        var tool = new MovePixelsTool(new ToolContext(d));

        tool.Drag((8, 8), (20, 20));

        for (int y = 4; y < 20; y++)
            for (int x = 4; x < 20; x++)
                Assert.Equal(red, d.Layers[0].Surface[x, y]);
        Assert.Equal(default, d.Layers[0].Surface[20, 4]);
    }

    [Fact]
    public void A_partly_selected_pixel_moves_in_part()
    {
        var (d, tool) = Setup(select: false);
        var mask = new SelectionMask(40, 40);
        mask[10, 10] = 128;
        d.Select(mask, CombineMode.Replace);

        tool.Nudge(20, 0);

        Assert.Equal(127, Layer(d)[10, 10].A);
        Assert.Equal(255, Layer(d)[30, 10].A);
        Assert.Equal(128, d.Selection.Coverage(30, 10));
    }

    [Fact]
    public void Changing_the_resampling_redraws_the_live_edit()
    {
        var (d, _) = Setup();
        var context = new ToolContext(d);
        var tool = new MovePixelsTool(context);
        // The right side handle, to one and a half times the width.
        tool.Drag((18, 14), (22, 14));
        var smooth = Snapshot(Layer(d));

        context.MoveResampling = Resampling.Nearest;

        Assert.NotEqual(smooth, Snapshot(Layer(d)));
        Assert.True(tool.HasLiveEdit);

        // Once finished, the tool no longer listens.
        tool.Finish();
        var finished = Snapshot(Layer(d));
        context.MoveResampling = Resampling.Bicubic;
        Assert.Equal(finished, Snapshot(Layer(d)));
    }

    [Fact]
    public void The_angle_is_reported_only_during_a_live_edit()
    {
        var (_, moveTool) = Setup();
        ITool tool = moveTool;
        Assert.Null(tool.Angle);
        tool.Nudge(1, 0);
        Assert.Equal(0, tool.Angle);
        tool.Drag((19, 14), (15, 19), secondary: true);
        Assert.Equal(90, tool.Angle!.Value, 3);
        tool.Finish();
        Assert.Null(tool.Angle);
    }

    [Fact]
    public void A_new_edit_can_follow_Finish()
    {
        var (d, tool) = Setup();
        tool.Nudge(2, 0);
        tool.Finish();
        tool.Nudge(2, 0);
        tool.Finish();
        Assert.Equal(new RectI(14, 10, 8, 8), d.Selection.Bounds);
        Assert.Equal(Color(10, 10), Layer(d)[14, 10]);
    }
}
