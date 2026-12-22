using Palitra.Core;
using Xunit;
using static Palitra.Core.Tests.TestImages;

namespace Palitra.Core.Tests;

public class ClipboardTests
{
    private static Document Painted()
    {
        var d = new Document(4, 3);
        Fill(d.Layers[0].Surface, Red);
        return d;
    }

    private static void SelectPixels(Document d, params (int X, int Y, byte Coverage)[] pixels)
    {
        var mask = new SelectionMask(d.Width, d.Height);
        foreach (var (x, y, coverage) in pixels) mask[x, y] = coverage;
        d.Select(mask, CombineMode.Replace);
    }

    [Fact]
    public void Copy_takes_the_selection_bounds_of_the_active_layer()
    {
        var d = Painted();
        SelectPixels(d, (1, 1, 255), (2, 2, 128));
        var copy = d.CopySelection(merged: false);

        Assert.Equal((2, 2), (copy.Width, copy.Height));
        Assert.Equal(Red, copy[0, 0]);
        Assert.Equal(0, copy[1, 0].A);
        Assert.Equal(128, copy[1, 1].A);
        Assert.Single(d.History.Entries);
    }

    [Fact]
    public void Copy_without_a_selection_takes_the_whole_layer_or_the_whole_image()
    {
        var d = Painted();
        d.AddLayer();
        var layer = d.CopySelection(merged: false);
        var merged = d.CopySelection(merged: true);

        Assert.Equal((4, 3), (layer.Width, layer.Height));
        Assert.Equal(default, layer[0, 0]);
        Assert.Equal(Red, merged[0, 0]);
    }

    [Fact]
    public void Erase_replaces_the_selected_pixels_and_deselects_in_one_step()
    {
        var d = Painted();
        SelectPixels(d, (0, 0, 255), (1, 0, 128));
        var transparentWhite = new Bgra(255, 255, 255, 0);
        d.EraseSelection(transparentWhite);

        Assert.Equal(transparentWhite, d.Layers[0].Surface[0, 0]);
        Assert.Equal(127, d.Layers[0].Surface[1, 0].A);
        Assert.Equal(Red, d.Layers[0].Surface[2, 0]);
        Assert.True(d.Selection.IsEmpty);
        d.History.Undo();
        Assert.Equal(Red, d.Layers[0].Surface[0, 0]);
        Assert.Equal(new RectI(0, 0, 2, 1), d.Selection.Bounds);
    }

    [Fact]
    public void Erase_without_a_selection_does_nothing()
    {
        var d = Painted();
        d.EraseSelection(default);
        Assert.Equal(Red, d.Layers[0].Surface[0, 0]);
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void Fill_colors_the_selection_and_keeps_it()
    {
        var d = Painted();
        SelectPixels(d, (0, 0, 255), (1, 0, 128));
        d.FillSelection(Blue);

        Assert.Equal(Blue, d.Layers[0].Surface[0, 0]);
        Assert.Equal(new Bgra(128, 0, 127, 255), d.Layers[0].Surface[1, 0]);
        Assert.Equal(Red, d.Layers[0].Surface[2, 0]);
        Assert.False(d.Selection.IsEmpty);
        Assert.Equal("Fill selection", d.History.Entries[^1].Name);
    }

    [Fact]
    public void Fill_without_a_selection_colors_the_whole_layer()
    {
        var d = Painted();
        d.FillSelection(Blue);
        Assert.All(Pixels(d.Layers[0].Surface), p => Assert.Equal(Blue, p));
    }

    [Fact]
    public void Paste_blends_into_the_active_layer_and_selects_the_area()
    {
        var d = Painted();
        var pixels = new Surface(2, 2);
        pixels[0, 0] = Blue;
        d.Paste(pixels, 3, 1);

        Assert.Equal(Blue, d.Layers[0].Surface[3, 1]);
        Assert.Equal(Red, d.Layers[0].Surface[3, 2]);
        Assert.Equal(new RectI(3, 1, 1, 2), d.Selection.Bounds);
        d.History.Undo();
        Assert.Equal(Red, d.Layers[0].Surface[3, 1]);
        Assert.True(d.Selection.IsEmpty);
    }

    [Fact]
    public void Paste_outside_the_canvas_does_nothing()
    {
        var d = Painted();
        d.Paste(new Surface(2, 2), 10, 10);
        Assert.Empty(d.History.Entries);
    }
}
