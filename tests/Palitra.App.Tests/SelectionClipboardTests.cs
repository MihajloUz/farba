using Avalonia.Input;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class SelectionClipboardTests
{
    private const KeyModifiers All = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift;

    private static void Select(Document document, int x, int y, int width, int height)
    {
        var mask = new SelectionMask(document.Width, document.Height);
        for (var row = y; row < y + height; row++)
            for (var column = x; column < x + width; column++) mask[column, row] = 255;
        document.Select(mask, CombineMode.Replace);
    }

    private static Rig Copied()
    {
        var rig = new Rig();
        Select(rig.Window.ActiveDocument, 10, 20, 30, 40);
        rig.Press(Key.C, All);
        rig.Window.ActiveDocument.Deselect();
        return rig;
    }

    [Fact]
    public Task The_outline_comes_back_without_touching_pixels() => Ui.Run(() =>
    {
        var rig = Copied();
        rig.Press(Key.V, All);
        var document = rig.Window.ActiveDocument;
        Assert.Equal(new RectI(10, 20, 30, 40), document.Selection.Bounds);
        Assert.Null(rig.Clipboard.Content);
        Assert.Equal(new Bgra(255, 255, 255, 255), document.Layers[0].Surface[10, 20]);
    });

    [Theory]
    [InlineData("add", 0, 20, 40, 40)]
    [InlineData("subtract", 0, 20, 10, 40)]
    [InlineData("intersect", 10, 20, 10, 40)]
    [InlineData("xor", 0, 20, 40, 40)]
    public Task Each_mode_combines_with_the_current_selection(string mode, int x, int y, int w, int h) => Ui.Run(() =>
    {
        var rig = Copied();
        Select(rig.Window.ActiveDocument, 0, 20, 20, 40);
        rig.Window.Run("edit.pasteSelection." + mode);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new RectI(x, y, w, h), rig.Window.ActiveDocument.Selection.Bounds);
    });

    [Fact]
    public Task A_smaller_image_gets_the_part_that_fits() => Ui.Run(() =>
    {
        var rig = Copied();
        rig.Dialogs.Size = (25, 30);
        rig.Window.Run("file.new");
        Dispatcher.UIThread.RunJobs();
        rig.Press(Key.V, All);
        Assert.Equal(new RectI(10, 20, 15, 10), rig.Window.ActiveDocument.Selection.Bounds);
    });

    [Fact]
    public Task With_nothing_copied_nothing_changes() => Ui.Run(() =>
    {
        var rig = new Rig();
        Select(rig.Window.ActiveDocument, 1, 1, 5, 5);
        rig.Press(Key.V, All);
        Assert.Equal(new RectI(1, 1, 5, 5), rig.Window.ActiveDocument.Selection.Bounds);
        Assert.Empty(rig.Dialogs.Errors);
    });
}
