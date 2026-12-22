using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

/// <summary>Gradient, line, shapes, clone stamp and recolor, driven through the window.</summary>
public class DrawingToolTests
{
    private static readonly Bgra Black = new(0, 0, 0, 255), White = new(255, 255, 255, 255),
        Red = new(0, 0, 255, 255);

    private static MainWindow Window(string tool)
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard()) { Width = 1200, Height = 800 };
        window.Show();
        window.Canvas.ZoomTo(1);
        window.SelectTool(tool);
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static Point At(MainWindow window, double x, double y) =>
        window.Canvas.TranslatePoint(window.Canvas.Tab!.View.ToView(new Point(x, y)), window)!.Value;

    private static void Drag(
        MainWindow window, (double X, double Y) from, (double X, double Y) to,
        RawInputModifiers keys = RawInputModifiers.None)
    {
        window.MouseDown(At(window, from.X, from.Y), MouseButton.Left, keys);
        window.MouseMove(At(window, to.X, to.Y), keys | RawInputModifiers.LeftMouseButton);
        window.MouseUp(At(window, to.X, to.Y), MouseButton.Left, keys);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(MainWindow window, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        window.KeyPress(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static Bgra Pixel(MainWindow window, int x, int y) => window.ActiveDocument.Layers[0].Surface[x, y];

    private static Bgra[] Picture(MainWindow window) =>
        [.. Enumerable.Range(0, window.ActiveDocument.Height)
            .SelectMany(y => window.ActiveDocument.Layers[0].Surface.Row(y).ToArray())];

    public static TheoryData<string, string> LiveTools => new()
    {
        { "shapes", "Shape" }, { "line", "Line" }, { "gradient", "Gradient" },
    };

    [Theory]
    [MemberData(nameof(LiveTools))]
    public Task Draw_change_a_setting_finish_and_undo(string tool, string entry) => Ui.Run(() =>
    {
        var window = Window(tool);
        var before = Picture(window);

        Drag(window, (100, 100), (300, 200));
        var drawn = Picture(window);
        Assert.NotEqual(before, drawn);
        Assert.True(window.FinishButton.IsVisible);

        window.Context.Primary = Red;
        Dispatcher.UIThread.RunJobs();
        Assert.NotEqual(drawn, Picture(window));

        Press(window, Key.Enter);
        Assert.False(window.FinishButton.IsVisible);
        Assert.Equal(entry, window.ActiveDocument.History.Entries[^1].Name);
        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal(before, Picture(window));
    });

    [Fact]
    public Task Clone_stamp_copies_from_the_ctrl_clicked_point() => Ui.Run(() =>
    {
        var window = Window("clone-stamp");
        var surface = window.ActiveDocument.Layers[0].Surface;
        for (var y = 80; y < 120; y++) surface.Row(y).Slice(80, 40).Fill(Red);
        window.Context.BrushSize = 10;

        Drag(window, (100, 100), (100, 100), RawInputModifiers.Control);
        Assert.Empty(window.ActiveDocument.History.Entries);
        Drag(window, (300, 100), (305, 100));

        Assert.Equal(Red, Pixel(window, 302, 100));
        Assert.Equal("Clone stamp", window.ActiveDocument.History.Entries[^1].Name);
        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal(White, Pixel(window, 302, 100));
    });

    [Fact]
    public Task Recolor_replaces_the_color_under_the_brush() => Ui.Run(() =>
    {
        var window = Window("recolor");
        window.Context.BrushSize = 10;
        window.Context.Primary = Red;

        Drag(window, (300, 100), (305, 100));

        Assert.Equal(Red, Pixel(window, 302, 100));
        Assert.Equal("Recolor", window.ActiveDocument.History.Entries[^1].Name);
        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal(White, Pixel(window, 302, 100));
    });

    [Theory]
    [InlineData("shapes", "Shape,Style,Width,Dash,Blend,Antialias")]
    [InlineData("line", "Width,Dash,Curve,Start cap,End cap,Blend,Antialias")]
    [InlineData("gradient", "Shape,Repeat,Channel,Blend")]
    [InlineData("clone-stamp", "Width,Hardness %,Tip,Smooth path,Pen pressure,Blend,Antialias")]
    [InlineData("recolor", "Width,Hardness %,Tip,Smooth path,Pen pressure,Tolerance %,Alpha,Sampling,Antialias")]
    public Task Each_tool_shows_only_its_own_settings(string tool, string expected) => Ui.Run(() =>
    {
        Assert.Equal(expected.Split(',').Order(), Settings(Window(tool)).Order());
    });

    [Fact]
    public Task Corner_radius_shows_only_for_the_rounded_rectangle() => Ui.Run(() =>
    {
        var window = Window("shapes");
        Assert.DoesNotContain("Corner radius", Settings(window));

        window.Context.ShapeKind = ShapeKind.Rectangle;
        Press(window, Key.A);

        Assert.Equal(ShapeKind.RoundedRectangle, window.Context.ShapeKind);
        Assert.Contains("Corner radius", Settings(window));
    });

    private static List<string> Settings(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        var row = ((Panel)window.FinishButton.Parent!).Children.OfType<WrapPanel>().Single();
        return
        [
            .. row.Children.Select(c => c switch
            {
                CheckBox box => (string)box.Content!,
                StackPanel field => ((TextBlock)field.Children[0]).Text!,
                _ => c.GetType().Name,
            }),
        ];
    }

    [Fact]
    public Task Shape_keys_step_through_the_shapes_and_back() => Ui.Run(() =>
    {
        var window = Window("shapes");

        Press(window, Key.A, KeyModifiers.Shift);
        Assert.Equal(Enum.GetValues<ShapeKind>()[^1], window.Context.ShapeKind);
        Press(window, Key.A);

        Assert.Equal(Enum.GetValues<ShapeKind>()[0], window.Context.ShapeKind);
    });

    [Fact]
    public Task Line_keys_change_the_caps_and_dash_of_the_open_line() => Ui.Run(() =>
    {
        var window = Window("line");
        window.Context.BrushSize = 8;
        Drag(window, (100, 100), (300, 100));
        var plain = Picture(window);

        Press(window, Key.OemComma);
        Press(window, Key.OemPeriod);
        Press(window, Key.OemQuestion);

        Assert.Equal((LineCap.Round, LineDash.Dash, LineCap.Round),
            (window.Context.StartCap, window.Context.LineDash, window.Context.EndCap));
        Assert.NotEqual(plain, Picture(window));
        Assert.True(window.FinishButton.IsVisible);
    });

    [Fact]
    public Task The_new_keys_leave_settings_alone_for_other_tools() => Ui.Run(() =>
    {
        var window = Window("brush");

        Press(window, Key.A);
        Press(window, Key.OemComma);
        Press(window, Key.OemPeriod);

        Assert.Equal((ShapeKind.Rectangle, LineCap.Flat, LineDash.Solid),
            (window.Context.ShapeKind, window.Context.StartCap, window.Context.LineDash));
    });
}
