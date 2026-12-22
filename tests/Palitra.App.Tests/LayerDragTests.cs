using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Xunit;

namespace Palitra.App.Tests;

public class LayerDragTests
{
    private static Rig ThreeLayers()
    {
        var rig = new Rig();
        rig.Window.Run("layers.add");
        rig.Window.Run("layers.add");
        Dispatcher.UIThread.RunJobs();
        return rig;
    }

    /// <summary>Rows run from the top layer down, as the panel shows them.</summary>
    private static Point Row(Rig rig, int row)
    {
        var control = rig.Window.LayerRows[row];
        return control.TranslatePoint(new Point(control.Bounds.Width - 12, control.Bounds.Height / 2), rig.Window)!.Value;
    }

    private static void Drag(Rig rig, Point from, Point to)
    {
        rig.Window.MouseDown(from, MouseButton.Left);
        rig.Window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        rig.Window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static string[] Names(Rig rig) => rig.Window.ActiveDocument.Layers.Select(l => l.Name).ToArray();

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    public Task Dragging_a_row_moves_the_layer_there(int fromRow, int toRow) => Ui.Run(() =>
    {
        var rig = ThreeLayers();
        var expected = Names(rig).ToList();
        var moved = expected[2 - fromRow];
        expected.RemoveAt(2 - fromRow);
        expected.Insert(2 - toRow, moved);

        Drag(rig, Row(rig, fromRow), Row(rig, toRow));

        Assert.Equal(expected, Names(rig));
        Assert.Equal(moved, rig.Window.ActiveDocument.Layers[rig.Window.ActiveDocument.ActiveLayerIndex].Name);
    });

    [Fact]
    public Task A_click_without_dragging_only_selects_the_layer() => Ui.Run(() =>
    {
        var rig = ThreeLayers();
        var before = Names(rig);
        var steps = rig.Window.ActiveDocument.History.Position;

        Drag(rig, Row(rig, 2), Row(rig, 2));

        Assert.Equal(before, Names(rig));
        Assert.Equal(0, rig.Window.ActiveDocument.ActiveLayerIndex);
        Assert.Equal(steps, rig.Window.ActiveDocument.History.Position);
    });
}
