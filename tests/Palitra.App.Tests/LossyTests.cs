using Avalonia.Input;
using Avalonia.Threading;
using Palitra.Core;
using Palitra.IO;
using Xunit;

namespace Palitra.App.Tests;

public class LossyTests
{
    private const KeyModifiers Ctrl = KeyModifiers.Control;

    private static Rig Layered(CloseChoice close = CloseChoice.Cancel)
    {
        var rig = new Rig();
        rig.Window.ActiveDocument.AddLayer();
        rig.Backend.Result = path => path.EndsWith(".palitra") ? SaveResult.Complete : SaveResult.LayersLost;
        rig.Dialogs.SavePath = "/tmp/a.png";
        rig.Dialogs.Flat = FlatChoice.Flatten;
        rig.Dialogs.Choice = close;
        return rig;
    }

    [Fact]
    public Task A_flattened_save_leaves_the_picture_unsaved() => Ui.Run(() =>
    {
        var rig = Layered();
        rig.Press(Key.S, Ctrl);
        rig.Press(Key.W, Ctrl);

        Assert.True(rig.Window.Tabs[0].IsDirty);
        Assert.Contains("layers are not in a.png", Assert.Single(rig.Dialogs.Notes));
        Assert.Single(rig.Window.ActiveDocument.Layers.Skip(1));
    });

    [Fact]
    public Task Saying_no_to_saving_the_layers_closes_without_asking_again() => Ui.Run(() =>
    {
        var rig = Layered(CloseChoice.Discard);
        rig.Press(Key.S, Ctrl);
        rig.Press(Key.W, Ctrl);
        Assert.Equal(1, rig.Dialogs.Prompts);
        Assert.Single(rig.Window.ActiveDocument.Layers);
    });

    [Fact]
    public Task Choosing_save_for_the_layers_offers_the_native_format() => Ui.Run(() =>
    {
        var rig = Layered(CloseChoice.Save);
        rig.Press(Key.S, Ctrl);
        rig.Dialogs.SavePath = "/tmp/a.palitra";
        rig.Press(Key.W, Ctrl);

        Assert.Equal(["/tmp/a.png", "/tmp/a.palitra"], rig.Backend.Saved);
        Assert.EndsWith(".palitra", rig.Dialogs.Suggested[^1]);
        Assert.Single(rig.Window.ActiveDocument.Layers);
    });

    [Fact]
    public Task Save_in_the_close_prompt_never_flattens_and_closes_silently() => Ui.Run(() =>
    {
        var rig = Layered(CloseChoice.Save);
        rig.Dialogs.Choices.Enqueue(CloseChoice.Save);
        rig.Dialogs.Choices.Enqueue(CloseChoice.Cancel);
        rig.Press(Key.W, Ctrl);

        Assert.Equal(2, rig.Dialogs.Prompts);
        Assert.Contains("layers are not in a.png", rig.Dialogs.Notes[^1]);
        Assert.Equal(2, rig.Window.ActiveDocument.Layers.Count);
    });

    [Fact]
    public Task The_flatten_question_is_not_repeated_for_the_same_file() => Ui.Run(() =>
    {
        var rig = Layered();
        rig.Press(Key.S, Ctrl);
        rig.Press(Key.S, Ctrl);
        Assert.Equal(1, rig.Dialogs.FlatPrompts);
        Assert.Empty(rig.Dialogs.Offers);
        Assert.Equal(2, rig.Backend.Saved.Count);
    });

    [Fact]
    public Task Lost_transparency_is_told_once_and_png_is_offered() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Backend.Result = path => path.EndsWith(".jpg") ? SaveResult.TransparencyLost : SaveResult.Complete;
        rig.Window.ActiveDocument.AddLayer();
        rig.Window.ActiveDocument.DeleteLayer(0);
        rig.Dialogs.SavePaths.Enqueue("/tmp/a.jpg");
        rig.Dialogs.SavePaths.Enqueue("/tmp/a.png");
        rig.Dialogs.Accept = ".png";

        rig.Press(Key.S, Ctrl);

        Assert.Contains("white", Assert.Single(rig.Dialogs.Offers));
        Assert.Equal(["/tmp/a.jpg", "/tmp/a.png"], rig.Backend.Saved);
        Assert.False(rig.Window.Tabs[0].IsDirty);
    });

    [Theory]
    [InlineData("file.new")]
    [InlineData("image.resize")]
    [InlineData("image.canvasSize")]
    public Task A_size_over_the_limit_is_refused_with_the_limit(string command) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Dialogs.Size = (20000, 13000);
        rig.Window.Run(command);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("250", Assert.Single(rig.Dialogs.Errors));
        Assert.Equal(1, rig.Window.TabCount);
        Assert.Equal(800, rig.Window.ActiveDocument.Width);
    });
}

public class SaveCopyNameTests
{
    [Theory]
    [InlineData(SaveResult.LayersLost, 1, ".palitra")] // one hidden or Multiply layer
    [InlineData(SaveResult.LayersLost, 2, ".palitra")]
    [InlineData(SaveResult.TransparencyLost, 1, ".png")]
    public Task Save_copy_suggests_a_format_that_keeps_what_was_lost(SaveResult lost, int layers, string extension) => Ui.Run(() =>
    {
        var rig = new Rig();
        for (var i = 1; i < layers; i++) rig.Window.ActiveDocument.AddLayer();
        if (layers == 1)
        {
            rig.Window.ActiveDocument.AddLayer();
            rig.Window.ActiveDocument.DeleteLayer(1);
        }
        rig.Backend.Result = _ => lost;
        rig.Dialogs.SavePath = "/tmp/a.bmp";
        rig.Press(Key.S, KeyModifiers.Control);

        rig.Dialogs.Choice = CloseChoice.Save;
        rig.Dialogs.SavePath = null; // cancel the picker, only the suggestion matters
        rig.Press(Key.W, KeyModifiers.Control);

        Assert.Equal("a" + extension, rig.Dialogs.Suggested[^1]);
    });
}
