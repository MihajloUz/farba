using Palitra.Core;
using Palitra.Tools.Moving;
using Xunit;
using static Palitra.Tools.Tests.MoveHelpers;

namespace Palitra.Tools.Tests;

public class MoveSelectionToolTests
{
    /// <summary>A 100x100 canvas with the box (20,30) 40x20 selected.</summary>
    private static (Document, MoveSelectionTool) Setup()
    {
        var d = new Document(100, 100);
        for (int y = 0; y < 100; y++)
            for (int x = 0; x < 100; x++)
                d.Layers[0].Surface[x, y] = new Bgra((byte)x, (byte)y, 0, 255);
        d.SelectBox(20, 30, 40, 20);
        return (d, new MoveSelectionTool(new ToolContext(d)));
    }

    [Fact]
    public void Dragging_inside_moves_the_outline_and_no_pixels()
    {
        var (d, tool) = Setup();
        var pixels = Snapshot(d.Layers[0].Surface);

        tool.Drag((30, 35), (40, 40));

        Assert.Equal("move-selection", tool.Id);
        Assert.Equal(new RectI(30, 35, 40, 20), d.Selection.Bounds);
        Assert.Equal(pixels, Snapshot(d.Layers[0].Surface));
        Assert.True(tool.HasLiveEdit);
    }

    [Fact]
    public void A_drag_far_outside_the_box_also_moves()
    {
        var (d, tool) = Setup();
        tool.Drag((95, 95), (90, 90));
        Assert.Equal(new RectI(15, 25, 40, 20), d.Selection.Bounds);
    }

    [Fact]
    public void Several_adjustments_are_one_undo_step()
    {
        var (d, tool) = Setup();
        int entries = d.History.Entries.Count;
        tool.Drag((30, 35), (40, 40));
        tool.Drag((40, 40), (45, 40));
        Assert.True(tool.Nudge(0, -10));
        tool.Finish();

        Assert.False(tool.HasLiveEdit);
        Assert.Equal(entries + 1, d.History.Entries.Count);
        Assert.Equal(new RectI(35, 25, 40, 20), d.Selection.Bounds);
        d.History.Undo();
        Assert.Equal(new RectI(20, 30, 40, 20), d.Selection.Bounds);
    }

    [Fact]
    public void Cancel_puts_the_selection_back()
    {
        var (d, tool) = Setup();
        int entries = d.History.Entries.Count;
        tool.Drag((30, 35), (60, 60));
        tool.Cancel();
        Assert.Equal(new RectI(20, 30, 40, 20), d.Selection.Bounds);
        Assert.Equal(entries, d.History.Entries.Count);
        Assert.False(tool.HasLiveEdit);
    }

    [Fact]
    public void Moving_off_the_canvas_and_back_keeps_the_whole_shape()
    {
        var (d, tool) = Setup();
        tool.Nudge(-50, 0);
        Assert.Equal(new RectI(0, 30, 10, 20), d.Selection.Bounds);
        tool.Nudge(50, 0);
        Assert.Equal(new RectI(20, 30, 40, 20), d.Selection.Bounds);
    }

    [Fact]
    public void A_click_or_a_move_back_to_the_start_adds_no_entry()
    {
        var (d, tool) = Setup();
        int entries = d.History.Entries.Count;
        tool.Drag((30, 35), (30, 35));
        Assert.False(tool.HasLiveEdit);
        tool.Nudge(5, 0);
        tool.Nudge(-5, 0);
        tool.Finish();
        Assert.Equal(entries, d.History.Entries.Count);
    }

    [Fact]
    public void Without_a_selection_there_is_nothing_to_move()
    {
        var d = new Document(10, 10);
        var tool = new MoveSelectionTool(new ToolContext(d));
        tool.Drag((2, 2), (5, 5));
        Assert.False(tool.Nudge(1, 0));
        Assert.Null(tool.Overlay);
        Assert.False(tool.HasLiveEdit);
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void Overlay_shows_the_box_with_eight_scale_handles_and_the_rotation_center()
    {
        var (_, tool) = Setup();
        var overlay = tool.Overlay!;
        Assert.Equal([(20, 30), (60, 30), (60, 50), (20, 50)], overlay.Outline);
        Assert.Equal(8, overlay.Handles.Count(h => h.Kind == HandleKind.Scale));
        Assert.Contains(new ToolHandle(60, 50, HandleKind.Scale), overlay.Handles);
        Assert.Contains(new ToolHandle(40, 40, HandleKind.RotationCenter), overlay.Handles);
    }

    [Theory]
    // corner drag, from (60,50) to (80,60)
    [InlineData(60, 50, 80, 60, false, false, 20, 30, 60, 30)]
    // Shift keeps the 2:1 ratio, taking the larger factor
    [InlineData(60, 50, 80, 60, true, false, 20, 30, 60, 30)]
    [InlineData(60, 50, 100, 50, true, false, 20, 30, 80, 40)]
    // Alt scales about the center
    [InlineData(60, 50, 70, 55, false, true, 10, 25, 60, 30)]
    [InlineData(60, 50, 80, 50, true, true, 0, 20, 80, 40)]
    // edge handles change one side
    [InlineData(60, 40, 80, 90, false, false, 20, 30, 60, 20)]
    [InlineData(40, 30, 0, 10, false, false, 20, 10, 40, 40)]
    // dragged past the opposite side
    [InlineData(60, 40, 10, 40, false, false, 10, 30, 10, 20)]
    public void Handles_scale(int fromX, int fromY, int toX, int toY, bool shift, bool alt, int x, int y, int w, int h)
    {
        var (d, tool) = Setup();
        tool.Drag((fromX, fromY), (toX, toY), shift, alt);
        Assert.Equal(new RectI(x, y, w, h), d.Selection.Bounds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rotation_starts_just_outside_the_box_or_with_the_right_button(bool secondary)
    {
        var (d, tool) = Setup();
        // A quarter turn about the center (40,40).
        if (secondary) tool.Drag((50, 40), (40, 50), secondary: true);
        else tool.Drag((68, 40), (40, 68));

        Assert.Equal(90, tool.Angle!.Value, 3);
        Assert.Equal(new RectI(30, 20, 20, 40), d.Selection.Bounds);
    }

    [Fact]
    public void Shift_rotates_in_15_degree_steps()
    {
        var (_, tool) = Setup();
        tool.Drag((68, 40), (65, 52), shift: true);
        Assert.Equal(30, tool.Angle!.Value, 3);
    }

    [Fact]
    public void The_rotation_center_can_be_moved()
    {
        var (d, tool) = Setup();
        tool.Drag((40, 40), (20, 30));
        Assert.False(tool.HasLiveEdit);
        Assert.Equal(new RectI(20, 30, 40, 20), d.Selection.Bounds);

        // Half a turn about the top left corner.
        tool.Drag((30, 30), (10, 30), secondary: true);
        Assert.Equal(new RectI(0, 10, 20, 20), d.Selection.Bounds);
    }

    [Fact]
    public void Handle_hit_areas_follow_the_zoom()
    {
        var (d, _) = Setup();
        var context = new ToolContext(d) { ImagePixelsPerScreenPixel = 0.25 };
        var tool = new MoveSelectionTool(context);
        // 4 image pixels from the corner handle is 16 screen pixels, so this rotates.
        tool.Drag((64, 50), (50, 64));
        Assert.NotEqual(0, tool.Angle);
    }

    [Fact]
    public void A_tiny_selection_can_still_be_moved_from_its_middle()
    {
        var d = new Document(100, 100);
        d.SelectBox(50, 50, 4, 4);
        var tool = new MoveSelectionTool(new ToolContext(d));
        tool.Drag((51, 51), (61, 51));
        Assert.Equal(new RectI(60, 50, 4, 4), d.Selection.Bounds);
    }
}
