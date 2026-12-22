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
        rig.Backend.SaveError = new IOException("Disk quota exceeded : '/tmp/.q1w2.tmp'", 122);
        rig.Dialogs.SavePath = "/tmp/" + name;
        rig.Dialogs.Choice = CloseChoice.Save;

        rig.Press(Key.S, KeyModifiers.Control);
        var error = Assert.Single(rig.Dialogs.Errors);
        Assert.Contains(name, error);
        Assert.Contains("not enough space in /tmp", error);
        Assert.DoesNotContain(".tmp'", error);
        Assert.Contains("still open and not saved", error);

        // Closing and choosing Save fails the same way, and the tab must stay.
        var document = rig.Window.ActiveDocument;
        rig.Press(Key.W, KeyModifiers.Control);
        Assert.Equal(2, rig.Dialogs.Errors.Count);
        Assert.Same(document, rig.Window.ActiveDocument);
        Assert.True(rig.Window.Tabs[0].IsDirty);
    });

    [Theory]
    [InlineData(28, true)] // no space left
    [InlineData(122, true)] // quota
    [InlineData(5, false)] // any other error keeps its own text
    public Task Only_a_full_disk_is_reworded(int code, bool reworded) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Backend.SaveError = new IOException("Something technical.", code);
        rig.Dialogs.SavePath = "/home/x/a.png";
        rig.Press(Key.S, KeyModifiers.Control);
        var error = Assert.Single(rig.Dialogs.Errors);
        Assert.Equal(reworded, error.Contains("not enough space in /home/x."));
        Assert.Equal(!reworded, error.Contains("Something technical"));
    });
}
