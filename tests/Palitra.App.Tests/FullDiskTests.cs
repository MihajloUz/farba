using Avalonia.Input;
using Xunit;

namespace Palitra.App.Tests;

public class FullDiskTests
{
    [Theory]
    [InlineData("a.palitra")]
    [InlineData("a.png")]
    [InlineData("a.jpg")]
    [InlineData("a.bmp")]
    [InlineData("a.webp")]
    public Task A_full_disk_is_reported_and_the_picture_stays_open_and_unsaved(string name) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.ActiveDocument.AddLayer();
        rig.Backend.SaveError = new IOException("Disk quota exceeded");
        rig.Dialogs.SavePath = "/tmp/" + name;
        rig.Dialogs.Choice = CloseChoice.Save;

        rig.Press(Key.S, KeyModifiers.Control);
        var error = Assert.Single(rig.Dialogs.Errors);
        Assert.Contains(name, error);
        Assert.Contains("Disk quota exceeded", error);
        Assert.Contains("still open and not saved", error);

        // Closing and choosing Save fails the same way, and the tab must stay.
        var document = rig.Window.ActiveDocument;
        rig.Press(Key.W, KeyModifiers.Control);
        Assert.Equal(2, rig.Dialogs.Errors.Count);
        Assert.Same(document, rig.Window.ActiveDocument);
        Assert.True(rig.Window.Tabs[0].IsDirty);
    });
}
