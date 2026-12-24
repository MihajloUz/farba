using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

/// <summary>Redo cancels a pending edit inside the engine, so the app must not call it then.</summary>
public class RedoTests
{
    private static Point At(MainWindow window, double x, double y) =>
        window.Canvas.TranslatePoint(window.Canvas.Tab!.View.ToView(new Point(x, y)), window)!.Value;

    /// <summary>Three history steps with the last one undone, then an edit left open.</summary>
    private static (MainWindow Window, FakeDialogs Dialogs) OpenEdit(string tool)
    {
        var dialogs = new FakeDialogs();
        var window = new MainWindow(new Engine(), dialogs, new FakeClipboard()) { Width = 1200, Height = 800 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var document = window.ActiveDocument;
        document.AddLayer();
        document.AddLayer();
        document.AddLayer();
        document.History.Undo();
        window.SelectTool(tool);
        window.MouseDown(At(window, 400, 300), MouseButton.Left);
        if (tool != "brush") window.MouseUp(At(window, 400, 300), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Canvas.Stroking || window.Canvas.Tool!.HasLiveEdit);
        return (window, dialogs);
    }

    private static void ClickHistory(MainWindow window, int row)
    {
        window.HistoryRows[row].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>What the next events would hit if the edit had been cancelled under the tool.</summary>
    private static void KeepWorking(MainWindow window)
    {
        window.MouseMove(At(window, 420, 320), RawInputModifiers.LeftMouseButton);
        window.Context.Primary = new Bgra(0, 0, 255, 255);
        window.Context.Tolerance = 20;
        window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    [Theory]
    [InlineData("fill")]
    [InlineData("magic-wand")]
    [InlineData("brush")]
    public Task Redo_does_nothing_and_is_disabled_while_an_edit_is_open(string tool) => Ui.Run(() =>
    {
        var (window, dialogs) = OpenEdit(tool);
        var history = window.ActiveDocument.History;
        var (position, count) = (history.Position, history.Entries.Count);
        Assert.All(window.RedoControls, control => Assert.False(control.IsEnabled));

        window.KeyPress(Key.Y, RawInputModifiers.Control, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((position, count), (history.Position, history.Entries.Count));
        Assert.True(window.Canvas.Stroking || window.Canvas.Tool!.HasLiveEdit);
        KeepWorking(window);
        Assert.Empty(dialogs.Errors);
    });

    [Theory]
    [InlineData("fill")]
    [InlineData("magic-wand")]
    [InlineData("brush")]
    public Task History_refuses_to_jump_forward_while_an_edit_is_open(string tool) => Ui.Run(() =>
    {
        var (window, dialogs) = OpenEdit(tool);
        var history = window.ActiveDocument.History;
        var (position, count) = (history.Position, history.Entries.Count);

        ClickHistory(window, count); // the undone step, last in the list

        Assert.Equal((position, count), (history.Position, history.Entries.Count));
        Assert.True(window.Canvas.Stroking || window.Canvas.Tool!.HasLiveEdit);
        KeepWorking(window);
        Assert.Empty(dialogs.Errors);
    });

    [Theory]
    [InlineData("fill")]
    [InlineData("magic-wand")]
    [InlineData("brush")]
    public Task History_going_back_finishes_the_edit_first(string tool) => Ui.Run(() =>
    {
        var (window, dialogs) = OpenEdit(tool);
        var history = window.ActiveDocument.History;

        ClickHistory(window, 0);

        Assert.Equal(0, history.Position);
        Assert.Equal(3, history.Entries.Count); // two layers and the finished edit
        Assert.False(window.Canvas.Stroking || window.Canvas.Tool!.HasLiveEdit);
        KeepWorking(window);
        Assert.Empty(dialogs.Errors);
        Assert.All(window.RedoControls, control => Assert.True(control.IsEnabled));
    });
}
