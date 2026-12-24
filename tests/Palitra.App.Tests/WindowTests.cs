using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class CloseTests
{
    private static Rig DirtyRig(CloseChoice choice)
    {
        var rig = new Rig();
        rig.Window.ActiveDocument.AddLayer();
        rig.Dialogs.Choice = choice;
        return rig;
    }

    [Fact]
    public Task Cancel_keeps_the_window_open() => Ui.Run(() =>
    {
        var rig = DirtyRig(CloseChoice.Cancel);
        rig.Close();
        Assert.True(rig.Window.IsVisible);
        Assert.Equal(1, rig.Dialogs.Prompts);
    });

    [Fact]
    public Task Discard_closes_without_saving() => Ui.Run(() =>
    {
        var rig = DirtyRig(CloseChoice.Discard);
        rig.Close();
        Assert.False(rig.Window.IsVisible);
        Assert.Empty(rig.Backend.Saved);
    });

    [Fact]
    public Task Save_writes_the_file_then_closes() => Ui.Run(() =>
    {
        var rig = DirtyRig(CloseChoice.Save);
        rig.Dialogs.SavePath = "/tmp/picture.png";
        rig.Close();
        Assert.False(rig.Window.IsVisible);
        Assert.Equal(["/tmp/picture.png"], rig.Backend.Saved);
    });

    [Fact]
    public Task Failed_save_keeps_the_window_open_and_reports_it() => Ui.Run(() =>
    {
        var rig = DirtyRig(CloseChoice.Save);
        rig.Dialogs.SavePath = "/tmp/picture.png";
        rig.Backend.SaveError = new IOException("The disk is full.");
        rig.Close();
        Assert.True(rig.Window.IsVisible);
        Assert.Contains("The disk is full.", Assert.Single(rig.Dialogs.Errors));
    });

    [Fact]
    public Task Cancelling_the_file_picker_keeps_the_window_open() => Ui.Run(() =>
    {
        var rig = DirtyRig(CloseChoice.Save);
        rig.Dialogs.SavePath = null;
        rig.Close();
        Assert.True(rig.Window.IsVisible);
    });

    [Fact]
    public Task Closing_a_dirty_tab_asks_first() => Ui.Run(() =>
    {
        var rig = DirtyRig(CloseChoice.Cancel);
        var document = rig.Window.ActiveDocument;
        rig.Press(Key.W, KeyModifiers.Control);
        Assert.Same(document, rig.Window.ActiveDocument);
        Assert.Equal(1, rig.Dialogs.Prompts);
    });
}

public class FileTests
{
    [Fact]
    public Task Unreadable_file_shows_an_error_and_opens_no_tab() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Backend.LoadError = new InvalidDataException("The file is damaged.");
        rig.Dialogs.OpenPath = "/tmp/broken.png";

        rig.Press(Key.O, KeyModifiers.Control);

        Assert.Equal(1, rig.Window.TabCount);
        Assert.Contains("broken.png", Assert.Single(rig.Dialogs.Errors));
    });

    [Fact]
    public Task Opened_file_gets_its_own_tab() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Dialogs.OpenPath = "/tmp/photo.png";
        rig.Press(Key.O, KeyModifiers.Control);
        Assert.Equal(2, rig.Window.TabCount);
        Assert.Equal(4, rig.Window.ActiveDocument.Width);
    });

    [Fact]
    public Task Paste_into_new_image_copies_the_clipboard_pixels() => Ui.Run(() =>
    {
        var rig = new Rig();
        var pixels = new Surface(3, 2);
        pixels[2, 1] = new Bgra(1, 2, 3, 4);
        rig.Clipboard.Content = pixels;

        rig.Press(Key.V, KeyModifiers.Control | KeyModifiers.Alt);

        var document = rig.Window.ActiveDocument;
        Assert.Equal((3, 2), (document.Width, document.Height));
        Assert.Equal(new Bgra(1, 2, 3, 4), document.Layers[0].Surface[2, 1]);
    });

    [Fact]
    public Task Copy_puts_the_active_layer_on_the_clipboard() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.ActiveDocument.Layers[0].Surface[1, 1] = new Bgra(9, 8, 7, 255);
        rig.Press(Key.C, KeyModifiers.Control);
        Assert.Equal(new Bgra(9, 8, 7, 255), rig.Clipboard.Content![1, 1]);
    });

    [Theory]
    [InlineData(Key.X, KeyModifiers.Control, 255)]
    [InlineData(Key.Delete, KeyModifiers.None, 0)]
    public Task Cut_leaves_transparent_white_and_erase_transparent_black(
        Key key, KeyModifiers modifiers, byte channel) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Press(Key.A, KeyModifiers.Control);
        rig.Press(key, modifiers);
        Assert.Equal(new Bgra(channel, channel, channel, 0), rig.Window.ActiveDocument.Layers[0].Surface[0, 0]);
    });

    [Fact]
    public Task Selecting_all_outlines_the_whole_image() => Ui.Run(() =>
    {
        var rig = new Rig();
        Assert.Empty(rig.Window.Canvas.SelectionEdges);
        rig.Press(Key.A, KeyModifiers.Control);
        Assert.Equal(4, rig.Window.Canvas.SelectionEdges.Count);
        rig.Press(Key.Z, KeyModifiers.Control);
        Assert.Empty(rig.Window.Canvas.SelectionEdges);
    });
}

public class CanvasTests
{
    private sealed class RecordingTool : ITool
    {
        public List<string> Events { get; } = [];
        public List<float> Pressures { get; } = [];
        public string Id => "brush";
        public void PointerDown(ToolInput input) { Events.Add($"down {input.Secondary}"); Pressures.Add(input.Pressure); if (Broken) throw new InvalidOperationException("The tool broke."); }
        public void PointerMove(ToolInput input) => Events.Add(input.BothButtons ? "move both" : "move");
        public void PointerUp(ToolInput input) => Events.Add("up");
        public void Cancel() { Events.Add("cancel"); Live = false; }
        public bool Live { get; set; }
        public bool Broken { get; set; }
        public bool HasLiveEdit => Live;
        public void Finish() { if (Live || Events is [.., "down False"]) Events.Add("finish"); Live = false; }
        public bool Nudge(int dx, int dy) { Events.Add($"nudge {dx} {dy}"); return true; }
    }

    private static Point Middle(Rig rig) =>
        rig.Window.Canvas.TranslatePoint(
            new Point(rig.Window.Canvas.Bounds.Width / 2, rig.Window.Canvas.Bounds.Height / 2), rig.Window)!.Value;

    [Fact]
    public Task Undo_during_a_stroke_cancels_the_stroke_only() => Ui.Run(() =>
    {
        var tool = new RecordingTool();
        var rig = new Rig(tool);

        rig.Window.ActiveDocument.AddLayer();
        rig.Window.MouseDown(Middle(rig), MouseButton.Left);
        rig.Press(Key.Z, KeyModifiers.Control);
        rig.Window.MouseUp(Middle(rig), MouseButton.Left);

        Assert.Equal(["down False", "cancel"], tool.Events);
        Assert.Equal(2, rig.Window.ActiveDocument.Layers.Count);
    });

    [Fact]
    public Task Right_button_is_passed_to_the_tool_as_secondary() => Ui.Run(() =>
    {
        var tool = new RecordingTool();
        var rig = new Rig(tool);

        rig.Window.MouseDown(Middle(rig), MouseButton.Right);
        rig.Window.MouseUp(Middle(rig), MouseButton.Right);

        Assert.Equal(["down True", "up"], tool.Events);
    });

    [Fact]
    public Task Only_the_invalidated_area_is_composited_again() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Canvas.Refresh();

        rig.Window.Canvas.Invalidate(new RectI(10, 10, 5, 7));

        Assert.Equal(new RectI(10, 10, 5, 7), rig.Window.Canvas.Refresh());
    });

    [Fact]
    public Task A_tool_that_fails_is_reported_and_the_work_survives() => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        tool.Broken = true;
        rig.Window.MouseDown(Middle(rig), MouseButton.Left);
        rig.Window.MouseUp(Middle(rig), MouseButton.Left);

        Assert.Contains("The tool broke.", Assert.Single(rig.Dialogs.Errors));
        Assert.Equal(["down False", "cancel"], tool.Events);
        Assert.True(rig.Window.IsVisible);
    });

    [Fact]
    public Task A_mouse_presses_at_full_strength() => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        rig.Window.MouseDown(Middle(rig), MouseButton.Left);
        rig.Window.MouseUp(Middle(rig), MouseButton.Left);
        Assert.Equal([1f], tool.Pressures);
    });

    [Theory]
    [InlineData(PointerType.Mouse, 0.5f, 1f)]
    [InlineData(PointerType.Touch, 0.5f, 1f)]
    [InlineData(PointerType.Pen, 0.25f, 0.25f)]
    public void Only_a_pen_reports_pressure(PointerType type, float reported, float expected) =>
        Assert.Equal(expected, CanvasView.Pressure(type, reported));

    [Fact]
    public Task A_second_button_during_a_drag_is_reported_as_a_move() => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        rig.Window.MouseDown(Middle(rig), MouseButton.Left);
        rig.Window.MouseDown(Middle(rig), MouseButton.Right, RawInputModifiers.LeftMouseButton);
        rig.Window.MouseUp(Middle(rig), MouseButton.Right, RawInputModifiers.LeftMouseButton);
        rig.Window.MouseUp(Middle(rig), MouseButton.Left);
        Assert.Equal(["down False", "move both", "move", "up"], tool.Events);
    });

    [Theory]
    [InlineData(Key.S, KeyModifiers.Control)]
    [InlineData(Key.N, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData(Key.E, KeyModifiers.None)]
    public Task A_command_during_a_stroke_finishes_it_first(Key key, KeyModifiers modifiers) => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        rig.Window.MouseDown(Middle(rig), MouseButton.Left);
        rig.Press(key, modifiers);
        Assert.Equal(["down False", "finish"], tool.Events);
    });

    private static (Rig, RecordingTool) WithTool()
    {
        var tool = new RecordingTool();
        var rig = new Rig(tool);
        return (rig, tool);
    }

    [Fact]
    public Task Undo_of_a_live_edit_cancels_it() => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        rig.Window.ActiveDocument.AddLayer();
        tool.Live = true;
        rig.Press(Key.Z, KeyModifiers.Control);
        Assert.Equal(["cancel"], tool.Events);
        Assert.Equal(2, rig.Window.ActiveDocument.Layers.Count);
    });

    [Theory]
    [InlineData(Key.Enter, KeyModifiers.None)]
    [InlineData(Key.Escape, KeyModifiers.None)]
    [InlineData(Key.D, KeyModifiers.Control)]
    [InlineData(Key.S, KeyModifiers.Control)]
    public Task Finishing_keys_and_saving_finish_the_live_edit(Key key, KeyModifiers modifiers) => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        tool.Live = true;
        rig.Press(key, modifiers);
        Assert.Equal(["finish"], tool.Events);
    });

    [Fact]
    public Task Changing_tool_finishes_the_live_edit() => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        tool.Live = true;
        rig.Press(Key.E);
        Assert.Equal(["finish"], tool.Events);
    });

    [Fact]
    public Task Arrow_keys_nudge_the_tool() => Ui.Run(() =>
    {
        var (rig, tool) = WithTool();
        rig.Press(Key.Left);
        rig.Press(Key.Down, KeyModifiers.Control);
        Assert.Equal(["nudge -1 0", "nudge 0 10"], tool.Events);
    });
}

public class ColorTests
{
    [Fact]
    public Task X_swaps_the_two_colors() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Press(Key.X);
        Assert.Equal(255, rig.Window.Context.Primary.R);
        Assert.Equal(0, rig.Window.Context.Secondary.R);
    });
}

public class ViewTests
{
    private static Rect ImageOnScreen(Rig rig)
    {
        var view = rig.Window.Canvas.Tab!.View;
        var document = rig.Window.ActiveDocument;
        return new Rect(view.Offset, new Size(document.Width, document.Height) * view.Zoom);
    }

    [Theory]
    [InlineData(1e12, 1e12)]
    [InlineData(-1e12, -1e12)]
    public Task Scrolling_cannot_lose_the_image(double dx, double dy) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Canvas.Scroll(dx, dy);
        var visible = ImageOnScreen(rig).Intersect(new Rect(rig.Window.Canvas.Bounds.Size));
        Assert.True(visible.Width >= 16 && visible.Height >= 16, $"visible: {visible}");
    });

    [Fact]
    public Task One_wheel_event_scrolls_a_limited_distance() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Canvas.ZoomTo(8);
        var before = ImageOnScreen(rig).Position;

        rig.Window.MouseWheel(new Point(600, 400), new Vector(0, -2_000_000_000));

        Assert.InRange(before.Y - ImageOnScreen(rig).Y, 1, 600);
    });

    [Theory]
    [InlineData(945, 1022)]
    [InlineData(1280, 820)]
    public Task A_new_window_shows_the_whole_image_in_the_middle(int width, int height) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Width = width;
        rig.Window.Height = height;
        Dispatcher.UIThread.RunJobs();

        var (image, canvas) = (ImageOnScreen(rig), rig.Window.Canvas.Bounds.Size);
        Assert.Equal(canvas.Width / 2, image.Center.X, 0.5);
        Assert.Equal(canvas.Height / 2, image.Center.Y, 0.5);
        Assert.True(new Rect(canvas).Contains(image), $"{image} in {canvas}");
    });

    [Fact]
    public Task A_view_the_user_chose_is_not_refitted_on_resize() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Canvas.ZoomTo(2);
        rig.Window.Width = 900;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, rig.Window.Canvas.Tab!.View.Zoom);
    });

    [Fact]
    public Task Resizing_the_window_keeps_the_image_centred() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Width = 900;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(rig.Window.Canvas.Bounds.Width / 2, ImageOnScreen(rig).Center.X, 0.5);
    });
}
