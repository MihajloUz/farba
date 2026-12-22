using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class EndToEndTests
{
    private static Point OnScreen(MainWindow window, double x, double y) =>
        window.Canvas.TranslatePoint(window.Canvas.Tab!.View.ToView(new Point(x, y)), window)!.Value;

    private static void Drag(MainWindow window, (double X, double Y) from, (double X, double Y) to)
    {
        window.MouseDown(OnScreen(window, from.X, from.Y), MouseButton.Left);
        for (var i = 1; i <= 10; i++)
            window.MouseMove(OnScreen(window, from.X + (to.X - from.X) * i / 10, from.Y + (to.Y - from.Y) * i / 10),
                RawInputModifiers.LeftMouseButton);
        window.MouseUp(OnScreen(window, to.X, to.Y), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 500 && !done(); i++)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.True(done());
    }

    [Fact]
    public Task Draw_save_and_reopen_keeps_the_pixels() => Ui.Run(async () =>
    {
        var path = Environment.GetEnvironmentVariable("PALITRA_E2E_OUT")
            ?? Path.Combine(Path.GetTempPath(), $"palitra-{Guid.NewGuid():N}.png");
        var dialogs = new FakeDialogs { SavePath = path, OpenPath = path };
        var window = new MainWindow(new Engine(), dialogs, new FakeClipboard()) { Width = 1200, Height = 800 };
        window.Show();
        window.Context.BrushSize = 24;

        Drag(window, (100, 100), (600, 450));
        window.Context.Primary = new Bgra(0, 0, 200, 255);
        Drag(window, (600, 100), (100, 450));
        var drawn = window.ActiveDocument;
        var pixels = drawn.CopySelection(merged: true);
        Assert.Equal(new Bgra(0, 0, 200, 255), pixels[350, 275]);
        Assert.Equal(new Bgra(0, 0, 0, 255), pixels[160, 142]);

        window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.None, null);
        await Until(() => !drawn.IsDirty);
        window.KeyPress(Key.O, RawInputModifiers.Control, PhysicalKey.None, null);
        await Until(() => window.ActiveDocument != drawn);

        var reopened = window.ActiveDocument.CopySelection(merged: true);
        Assert.Empty(dialogs.Errors);
        for (var y = 0; y < pixels.Height; y++)
            Assert.True(pixels.Row(y).SequenceEqual(reopened.Row(y)), $"row {y} differs");
        if (Environment.GetEnvironmentVariable("PALITRA_E2E_OUT") is null) File.Delete(path);
    });
}

public class AvailabilityTests
{
    [Fact]
    public Task Tools_that_are_not_built_yet_cannot_be_picked() => Ui.Run(() =>
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard());
        window.Show();
        Assert.False(window.IsToolAvailable("magic-wand"));
        Assert.True(window.IsToolAvailable("zoom"));

        window.SelectTool("magic-wand");
        Assert.Equal("brush", window.ToolId);

        // S walks only the tools that exist.
        window.KeyPress(Key.S, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyPress(Key.S, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal("select-rectangle", window.ToolId);
    });
}
