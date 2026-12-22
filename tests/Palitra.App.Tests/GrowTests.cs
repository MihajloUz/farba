using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class GrowTests
{
    private static readonly Bgra Red = new(0, 0, 255, 255);

    private static Surface Picture(int width, int height)
    {
        var surface = new Surface(width, height);
        for (var y = 0; y < height; y++) surface.Row(y).Fill(Red);
        return surface;
    }

    private static Rig Run(string command, GrowChoice choice, int width, int height)
    {
        var rig = new Rig();
        rig.Clipboard.Content = Picture(width, height);
        rig.Backend.Loaded = () => new Document(width, height, [new Layer("Background", Picture(width, height))]);
        rig.Dialogs.OpenPath = "/tmp/big.png";
        rig.Dialogs.Grow = choice;
        rig.Window.Run(command);
        Dispatcher.UIThread.RunJobs();
        return rig;
    }

    [Theory]
    [InlineData("edit.paste", 1)]
    [InlineData("edit.pasteLayer", 2)]
    [InlineData("layers.import", 2)]
    public Task A_larger_picture_can_enlarge_the_canvas(string command, int layers) => Ui.Run(() =>
    {
        var document = Run(command, GrowChoice.Enlarge, 900, 500).Window.ActiveDocument;
        Assert.Equal((900, 600), (document.Width, document.Height));
        Assert.Equal(layers, document.Layers.Count);
        Assert.Equal(Red, document.Layers[^1].Surface[899, 499]);
        Assert.Equal(Red, document.Layers[^1].Surface[0, 0]);
    });

    [Theory]
    [InlineData("edit.paste")]
    [InlineData("edit.pasteLayer")]
    [InlineData("layers.import")]
    public Task Keeping_the_size_still_adds_the_picture(string command) => Ui.Run(() =>
    {
        var document = Run(command, GrowChoice.Keep, 900, 500).Window.ActiveDocument;
        Assert.Equal((800, 600), (document.Width, document.Height));
        Assert.True(document.History.Position > 0);
    });

    [Theory]
    [InlineData("edit.paste")]
    [InlineData("edit.pasteLayer")]
    [InlineData("layers.import")]
    public Task Cancel_changes_nothing(string command) => Ui.Run(() =>
    {
        var document = Run(command, GrowChoice.Cancel, 900, 500).Window.ActiveDocument;
        Assert.Equal((800, 600), (document.Width, document.Height));
        Assert.Equal(0, document.History.Position);
    });

    [Fact]
    public Task A_picture_that_fits_asks_nothing() => Ui.Run(() =>
        Assert.Equal(0, Run("edit.paste", GrowChoice.Cancel, 800, 600).Dialogs.GrowPrompts));

    [Fact]
    public Task A_canvas_over_the_limit_is_refused() => Ui.Run(() =>
    {
        var rig = Run("edit.paste", GrowChoice.Enlarge, 500_000, 1);
        Assert.Contains("too large", Assert.Single(rig.Dialogs.Errors));
        Assert.Equal(800, rig.Window.ActiveDocument.Width);
    });
}
