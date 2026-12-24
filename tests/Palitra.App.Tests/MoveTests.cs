using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class MoveTests
{
    private static readonly Bgra Red = new(0, 0, 255, 255), White = new(255, 255, 255, 255);

    /// <summary>A red square at 100..200 on white, selected with the rectangle tool.</summary>
    private static MainWindow Selected()
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard()) { Width = 1200, Height = 800 };
        window.Show();
        // The room for the options bar is reserved after the first frame and moves the canvas.
        Dispatcher.UIThread.RunJobs();
        var surface = window.ActiveDocument.Layers[0].Surface;
        for (var y = 100; y < 200; y++) surface.Row(y).Slice(100, 100).Fill(Red);
        window.Canvas.Invalidate(new RectI(0, 0, 800, 600));
        window.Canvas.ZoomTo(1);
        window.SelectTool("select-rectangle");
        Drag(window, (100, 100), (200, 200));
        Assert.Equal(new RectI(100, 100, 100, 100), window.ActiveDocument.Selection.Bounds);
        window.SelectTool("move-pixels");
        return window;
    }

    private static Point At(MainWindow window, double x, double y) =>
        window.Canvas.TranslatePoint(window.Canvas.Tab!.View.ToView(new Point(x, y)), window)!.Value;

    private static void Drag(MainWindow window, (double X, double Y) from, (double X, double Y) to)
    {
        window.MouseDown(At(window, from.X, from.Y), MouseButton.Left);
        window.MouseMove(At(window, to.X, to.Y), RawInputModifiers.LeftMouseButton);
        window.MouseUp(At(window, to.X, to.Y), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(MainWindow window, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        window.KeyPress(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static Bgra Pixel(MainWindow window, int x, int y) => window.ActiveDocument.Layers[0].Surface[x, y];

    [Fact]
    public Task Move_finish_and_undo() => Ui.Run(() =>
    {
        var window = Selected();
        Drag(window, (130, 130), (430, 130)); // the middle is the rotation center

        Assert.Equal(Red, Pixel(window, 450, 150));
        Assert.True(window.FinishButton.IsVisible);
        Press(window, Key.Enter);
        Assert.False(window.FinishButton.IsVisible);
        Assert.Equal("Move pixels", window.ActiveDocument.History.Entries[^1].Name);

        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal(Red, Pixel(window, 150, 150));
        Assert.Equal(White, Pixel(window, 450, 150));
    });

    [Fact]
    public Task Dragging_a_corner_scales() => Ui.Run(() =>
    {
        var window = Selected();
        Drag(window, (200, 200), (300, 300));
        Assert.Equal(Red, Pixel(window, 280, 280));
    });

    [Fact]
    public Task Dragging_just_outside_the_box_rotates_and_shows_the_angle() => Ui.Run(() =>
    {
        var window = Selected();
        window.MouseDown(At(window, 215, 150), MouseButton.Left);
        window.MouseMove(At(window, 150, 215), RawInputModifiers.LeftMouseButton);

        Assert.Contains("90", window.AngleText);
        window.MouseUp(At(window, 150, 215), MouseButton.Left);
        Press(window, Key.Enter);
        Assert.Equal("", window.AngleText);
    });

    [Theory]
    [InlineData(Key.Right, KeyModifiers.None, 101)]
    [InlineData(Key.Right, KeyModifiers.Control, 110)]
    public Task Arrows_nudge_the_pixels(Key key, KeyModifiers modifiers, int left) => Ui.Run(() =>
    {
        var window = Selected();
        Press(window, key, modifiers);
        Assert.Equal(default, Pixel(window, left - 1, 150));
        Assert.Equal(Red, Pixel(window, left, 150));
        Assert.True(window.FinishButton.IsVisible);
    });

    [Theory]
    [InlineData(130, 130, CanvasPointer.Move)]
    [InlineData(150, 150, CanvasPointer.Pivot)]
    [InlineData(200, 200, CanvasPointer.ScaleBottomRight)]
    [InlineData(150, 100, CanvasPointer.ScaleTop)]
    [InlineData(215, 150, CanvasPointer.Rotate)]
    [InlineData(400, 400, CanvasPointer.Move)]
    public Task The_pointer_shows_what_a_drag_would_do(double x, double y, CanvasPointer expected) => Ui.Run(() =>
    {
        var window = Selected();
        window.MouseMove(At(window, x, y));
        Assert.Equal(expected, window.Canvas.Pointer);
    });

    [Fact]
    public Task Redo_waits_while_a_move_is_live() => Ui.Run(() =>
    {
        var window = Selected();
        var history = window.ActiveDocument.History;
        window.ActiveDocument.AddLayer();
        history.Undo();
        Press(window, Key.Right);
        var (position, count) = (history.Position, history.Entries.Count);

        Assert.All(window.RedoControls, control => Assert.False(control.IsEnabled));
        Press(window, Key.Y, KeyModifiers.Control);
        window.HistoryRows[count].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((position, count), (history.Position, history.Entries.Count));
        Assert.True(window.Canvas.Tool!.HasLiveEdit);
        Press(window, Key.Right);
        Assert.Equal(Red, Pixel(window, 102, 150));
    });

    [Fact]
    public Task Pasting_switches_to_move_pixels() => Ui.Run(() =>
    {
        var clipboard = new FakeClipboard { Content = new Surface(10, 10) };
        var window = new MainWindow(new Engine(), new FakeDialogs(), clipboard);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Press(window, Key.V, KeyModifiers.Control);
        Assert.Equal("move-pixels", window.ToolId);
        Assert.NotNull(window.Canvas.Tool!.Overlay);
    });
}

public class OptionsBarTests
{
    [Theory]
    [InlineData(945)]
    [InlineData(1280)]
    public Task Changing_tool_does_not_move_the_canvas(int width) => Ui.Run(() =>
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard()) { Width = width, Height = 900 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var tops = new List<string>();
        foreach (var tool in ToolCatalog.All)
        {
            window.SelectTool(tool.Id);
            Dispatcher.UIThread.RunJobs();
            tops.Add($"{window.Canvas.TranslatePoint(default, window)!.Value.Y}");
        }
        Assert.Single(tops.Distinct());
    });
}
