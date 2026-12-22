using Avalonia.Input;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class SaveTests
{
    private static void Save(Rig rig) => rig.Press(Key.S, KeyModifiers.Control);

    [Fact]
    public Task Layers_saved_to_a_flat_format_need_a_yes() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.ActiveDocument.AddLayer();
        rig.Dialogs.SavePath = "/tmp/a.png";
        rig.Dialogs.Flat = FlatChoice.Cancel;
        Save(rig);
        Assert.Equal(1, rig.Dialogs.FlatPrompts);
        Assert.Empty(rig.Backend.Saved);
        Assert.True(rig.Window.ActiveDocument.IsDirty);
    });

    [Fact]
    public Task Keeping_layers_opens_the_picker_again_with_the_native_name() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.ActiveDocument.AddLayer();
        rig.Dialogs.SavePaths.Enqueue("/tmp/a.png");
        rig.Dialogs.SavePaths.Enqueue("/tmp/a.palitra");
        rig.Dialogs.Flat = FlatChoice.KeepLayers;
        Save(rig);
        Assert.Equal(["/tmp/a.palitra"], rig.Backend.Saved);
        Assert.Equal("a.palitra", rig.Dialogs.Suggested[^1]);
    });

    [Fact]
    public Task A_read_only_file_is_reported_and_save_as_is_offered() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Backend.ReadOnly = "/tmp/locked.png";
        rig.Dialogs.SavePaths.Enqueue("/tmp/locked.png");
        rig.Dialogs.SavePaths.Enqueue("/tmp/copy.png");
        Save(rig);
        Assert.Single(rig.Dialogs.Errors);
        Assert.Equal(["/tmp/copy.png"], rig.Backend.Saved);
    });

    [Theory]
    [InlineData(1, ".png")]
    [InlineData(2, ".palitra")]
    public Task Suggested_format_depends_on_the_layer_count(int layers, string extension) => Ui.Run(() =>
    {
        var rig = new Rig();
        if (layers == 2) rig.Window.ActiveDocument.AddLayer();
        Save(rig);
        Assert.EndsWith(extension, Assert.Single(rig.Dialogs.Suggested));
    });

    [Fact]
    public Task Quality_is_asked_once_per_file() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Dialogs.SavePath = "/tmp/a.jpg";
        Save(rig);
        Save(rig);
        Assert.Equal([".jpg"], rig.Dialogs.QualityPrompts);
        Assert.Equal([80, 80], rig.Backend.Options.Select(o => o.Quality));
    });

    [Fact]
    public Task Editing_waits_until_a_save_finishes() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Backend.Gate = new TaskCompletionSource();
        rig.Dialogs.SavePath = "/tmp/a.png";
        Save(rig);

        rig.Press(Key.N, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Single(rig.Window.ActiveDocument.Layers);

        rig.Backend.Gate.SetResult();
        Dispatcher.UIThread.RunJobs();
        rig.Press(Key.N, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Equal(2, rig.Window.ActiveDocument.Layers.Count);
    });

    [Fact]
    public Task A_real_file_round_trips_through_the_engine() => Ui.Run(() =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"palitra-{Guid.NewGuid():N}.png");
        try
        {
            var engine = new Engine();
            var document = new Document(3, 2);
            document.Layers[0].Surface[2, 1] = new Bgra(1, 2, 3, 255);
            engine.Save(document, path, new()).GetAwaiter().GetResult();
            var loaded = engine.Load(path).GetAwaiter().GetResult();
            Assert.Equal(new Bgra(1, 2, 3, 255), loaded.Layers[0].Surface[2, 1]);
        }
        finally
        {
            File.Delete(path);
        }
    });

    [Theory]
    [InlineData("pencil")]
    [InlineData("brush")]
    [InlineData("eraser")]
    [InlineData("fill")]
    [InlineData("color-picker")]
    [InlineData("select-rectangle")]
    public Task The_engine_creates_each_merged_tool(string id) => Ui.Run(() =>
        Assert.Equal(id, new Engine().CreateTool(id, new ToolContext(new Document(2, 2)))?.Id));
}
