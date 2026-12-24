using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

/// <summary>Runs against the real tools, so a lost or crashed edit shows in the pixels.</summary>
public class LostWorkTests
{
    private static readonly Bgra White = new(255, 255, 255, 255), Black = new(0, 0, 0, 255);

    private static (MainWindow Window, FakeDialogs Dialogs, FakeClipboard Clipboard) Start()
    {
        var dialogs = new FakeDialogs();
        var clipboard = new FakeClipboard();
        var window = new MainWindow(new Engine(), dialogs, clipboard) { Width = 1200, Height = 800 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.Context.BrushSize = 20;
        return (window, dialogs, clipboard);
    }

    private static Point At(MainWindow window, double x, double y) =>
        window.Canvas.TranslatePoint(window.Canvas.Tab!.View.ToView(new Point(x, y)), window)!.Value;

    private static void Press(MainWindow window, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        window.KeyPress(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static void HoldStroke(MainWindow window)
    {
        window.MouseDown(At(window, 400, 300), MouseButton.Left);
        window.MouseMove(At(window, 450, 300), RawInputModifiers.LeftMouseButton);
    }

    private static Bgra Pixel(Document d, int x = 425, int y = 300) => d.Layers[0].Surface[x, y];

    [Theory]
    [InlineData(Key.OemCloseBrackets, KeyModifiers.None)]
    [InlineData(Key.X, KeyModifiers.None)]
    [InlineData(Key.OemPlus, KeyModifiers.Control)]
    [InlineData(Key.F5, KeyModifiers.None)]
    [InlineData(Key.E, KeyModifiers.None)]
    [InlineData(Key.N, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData(Key.N, KeyModifiers.Control)]
    public Task A_shortcut_during_a_stroke_keeps_the_stroke(Key key, KeyModifiers modifiers) => Ui.Run(() =>
    {
        var (window, _, _) = Start();
        var document = window.ActiveDocument;
        HoldStroke(window);
        Press(window, key, modifiers);
        Assert.Equal(Black, Pixel(document));
        Assert.Equal("Brush", document.History.Entries[0].Name);
    });

    [Fact]
    public Task Saving_during_a_stroke_writes_the_stroke() => Ui.Run(async () =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"palitra-{Guid.NewGuid():N}.png");
        var (window, dialogs, _) = Start();
        dialogs.SavePath = path;
        var document = window.ActiveDocument;
        HoldStroke(window);
        Press(window, Key.S, KeyModifiers.Control);
        for (var i = 0; i < 500 && document.IsDirty; i++) { await Task.Delay(10); Dispatcher.UIThread.RunJobs(); }
        Assert.Equal(Black, Pixel(Palitra.IO.ImageFile.Load(path)));
        File.Delete(path);
    });

    [Fact]
    public Task Undo_during_a_stroke_still_drops_it() => Ui.Run(() =>
    {
        var (window, _, _) = Start();
        var document = window.ActiveDocument;
        HoldStroke(window);
        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal(White, Pixel(document));
    });

    [Fact]
    public Task Closing_the_window_during_a_stroke_keeps_it_and_asks() => Ui.Run(() =>
    {
        var (window, dialogs, _) = Start();
        HoldStroke(window);
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, dialogs.Prompts);
        Assert.Equal(Black, Pixel(window.ActiveDocument));
    });

    private static void LiveFill(MainWindow window)
    {
        window.ActiveDocument.AddLayer();
        window.SelectTool("fill");
        window.MouseDown(At(window, 400, 300), MouseButton.Left);
        window.MouseUp(At(window, 400, 300), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Canvas.Tool!.HasLiveEdit);
    }

    [Theory]
    [InlineData("color")]
    [InlineData("tolerance")]
    [InlineData("arrow")]
    public Task Hiding_a_layer_during_a_live_fill_keeps_the_fill(string then) => Ui.Run(() =>
    {
        var (window, dialogs, _) = Start();
        LiveFill(window);

        var box = window.LayerRows[0].GetLogicalDescendants().OfType<CheckBox>().Single();
        box.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        if (then == "color") window.Context.Primary = new Bgra(0, 0, 255, 255);
        if (then == "tolerance") window.Context.Tolerance = 10;
        if (then == "arrow") Press(window, Key.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(dialogs.Errors);
        Assert.Equal(Black, window.ActiveDocument.Layers[1].Surface[400, 300]);
        Assert.False(window.ActiveDocument.Layers[1].Visible);
    });

    [Fact]
    public Task Jumping_in_history_during_a_live_fill_does_not_crash() => Ui.Run(() =>
    {
        var (window, dialogs, _) = Start();
        LiveFill(window);
        window.HistoryRows[0].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        window.Context.Primary = new Bgra(0, 0, 255, 255);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(dialogs.Errors);
        Assert.Single(window.ActiveDocument.Layers);
    });

    [Fact]
    public Task An_error_nobody_caught_is_shown_and_the_window_stays() => Ui.Run(() =>
    {
        var (window, dialogs, _) = Start();
        Dispatcher.UIThread.Post(() => throw new InvalidOperationException("Something broke."));
        Dispatcher.UIThread.RunJobs();
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("Something broke.", Assert.Single(dialogs.Errors));
        Assert.True(window.IsVisible);
        window.Close();
    });

    [Fact]
    public Task A_pasted_image_is_unsaved_until_it_is_written() => Ui.Run(() =>
    {
        var (window, dialogs, clipboard) = Start();
        clipboard.Content = new Surface(5, 5);
        Press(window, Key.V, KeyModifiers.Control | KeyModifiers.Alt);
        Assert.Equal(2, window.TabCount);

        Press(window, Key.W, KeyModifiers.Control);

        Assert.Equal(1, dialogs.Prompts);
        Assert.Equal(2, window.TabCount);
    });

    [Fact]
    public Task A_new_blank_image_closes_without_asking() => Ui.Run(() =>
    {
        var (window, dialogs, _) = Start();
        Press(window, Key.W, KeyModifiers.Control);
        Assert.Equal(0, dialogs.Prompts);
    });
}
