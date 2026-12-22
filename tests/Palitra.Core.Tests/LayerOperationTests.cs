using Palitra.Core;
using Xunit;
using static Palitra.Core.Tests.TestImages;

namespace Palitra.Core.Tests;

public class LayerOperationTests
{
    private static string Names(Document d) => string.Join(",", d.Layers.Select(l => l.Name));

    private static Document ThreeLayers()
    {
        var d = new Document(4, 4);
        d.AddLayer();
        d.AddLayer();
        return d;
    }

    [Fact]
    public void Add_puts_a_transparent_layer_above_the_active_one()
    {
        var d = ThreeLayers();
        d.ActiveLayerIndex = 0;
        d.AddLayer();
        Assert.Equal("Background,Layer 4,Layer 2,Layer 3", Names(d));
        Assert.Equal(1, d.ActiveLayerIndex);
        Assert.Equal(default, d.Layers[1].Surface[0, 0]);

        d.History.Undo();
        Assert.Equal("Background,Layer 2,Layer 3", Names(d));
        Assert.Equal(0, d.ActiveLayerIndex);
        d.History.Redo();
        Assert.Equal("Background,Layer 4,Layer 2,Layer 3", Names(d));
    }

    [Fact]
    public void A_pasted_layer_holds_the_pixels_at_the_offset_and_clips_the_rest()
    {
        var d = new Document(4, 4);
        var pixels = new Surface(3, 3);
        Fill(pixels, Red);
        d.AddLayer("Pasted", pixels, 2, -1);

        var layer = d.Layers[1];
        Assert.Equal("Pasted", layer.Name);
        Assert.Equal(1, d.ActiveLayerIndex);
        Assert.Equal(Red, layer.Surface[2, 0]);
        Assert.Equal(Red, layer.Surface[3, 1]);
        Assert.Equal(default, layer.Surface[1, 0]);
        Assert.Equal(default, layer.Surface[2, 2]);
        d.History.Undo();
        Assert.Single(d.Layers);
    }

    [Fact]
    public void Delete_and_undo()
    {
        var d = ThreeLayers();
        var removed = d.Layers[2];
        d.DeleteLayer(2);
        Assert.Equal("Background,Layer 2", Names(d));
        Assert.Equal(1, d.ActiveLayerIndex);
        d.History.Undo();
        Assert.Same(removed, d.Layers[2]);
        Assert.Equal(2, d.ActiveLayerIndex);
    }

    [Fact]
    public void The_last_layer_cannot_be_deleted()
    {
        var d = new Document(2, 2);
        Assert.Throws<InvalidOperationException>(() => d.DeleteLayer(0));
        Assert.Single(d.Layers);
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void Duplicate_copies_properties_and_does_not_share_pixels()
    {
        var d = new Document(2, 2);
        d.SetLayerProperties(0, new("Sky", false, 100, BlendMode.Screen));
        d.DuplicateLayer(0);

        var copy = d.Layers[1];
        Assert.Equal(("Sky", false, (byte)100, BlendMode.Screen), (copy.Name, copy.Visible, copy.Opacity, copy.BlendMode));
        Assert.Equal(1, d.ActiveLayerIndex);
        Paint(d, 0, 0, Red);
        Assert.Equal(default, d.Layers[0].Surface[0, 0]);
    }

    [Fact]
    public void Move_reorders_and_undoes()
    {
        var d = ThreeLayers();
        d.MoveLayer(0, 2);
        Assert.Equal("Layer 2,Layer 3,Background", Names(d));
        Assert.Equal(2, d.ActiveLayerIndex);
        d.History.Undo();
        Assert.Equal("Background,Layer 2,Layer 3", Names(d));
    }

    [Fact]
    public void Properties_undo_and_unchanged_properties_add_no_entry()
    {
        var d = new Document(2, 2);
        d.SetLayerProperties(0, new("Background", true, 255, BlendMode.Normal));
        Assert.Empty(d.History.Entries);
        d.SetLayerProperties(0, new("Sky", false, 10, BlendMode.Xor));
        d.History.Undo();
        var l = d.Layers[0];
        Assert.Equal(("Background", true, (byte)255, BlendMode.Normal), (l.Name, l.Visible, l.Opacity, l.BlendMode));
        d.History.Redo();
        Assert.Equal(("Sky", false, (byte)10, BlendMode.Xor), (l.Name, l.Visible, l.Opacity, l.BlendMode));
    }

    [Fact]
    public void Merge_down_keeps_the_visible_result_and_undoes()
    {
        var d = new Document(2, 1);
        Fill(d.Layers[0].Surface, White);
        d.AddLayer();
        Fill(d.Layers[1].Surface, Black);
        d.SetLayerProperties(1, new("Top", true, 128, BlendMode.Normal));
        var expected = new Surface(2, 1);
        Compositor.Render(d, new RectI(0, 0, 2, 1), expected);
        var lowerBefore = Pixels(d.Layers[0].Surface);

        d.MergeLayerDown(1);
        Assert.Equal("Background", Names(d));
        Assert.Equal(Pixels(expected), Pixels(d.Layers[0].Surface));
        Assert.Equal(0, d.ActiveLayerIndex);

        d.History.Undo();
        Assert.Equal("Background,Top", Names(d));
        Assert.Equal(lowerBefore, Pixels(d.Layers[0].Surface));
    }

    [Fact]
    public void The_bottom_layer_cannot_be_merged_down() =>
        Assert.Throws<InvalidOperationException>(() => new Document(2, 2).MergeLayerDown(0));

    [Fact]
    public void Earlier_pixel_edits_still_undo_after_a_merge_is_undone()
    {
        var d = new Document(2, 2);
        d.AddLayer();
        d.ActiveLayerIndex = 0;
        Paint(d, 0, 0, Red);
        d.MergeLayerDown(1);
        d.History.Undo();
        d.History.Undo();
        Assert.Equal(default, d.Layers[0].Surface[0, 0]);
    }

    [Fact]
    public void Flatten_leaves_one_layer()
    {
        var d = ThreeLayers();
        Paint(d, 1, 1, Red);
        d.Flatten();
        Assert.Single(d.Layers);
        Assert.Equal(Red, d.Layers[0].Surface[1, 1]);
        d.History.Undo();
        Assert.Equal(3, d.Layers.Count);
    }

    [Fact]
    public void Flip_layer_changes_only_that_layer()
    {
        var d = new Document(3, 2);
        d.AddLayer();
        Fill(d.Layers[0].Surface, White);
        Paint(d, 0, 0, Red);
        d.FlipLayer(1, FlipAxis.Horizontal);
        Assert.Equal(Red, d.Layers[1].Surface[2, 0]);
        d.FlipLayer(1, FlipAxis.Vertical);
        Assert.Equal(Red, d.Layers[1].Surface[2, 1]);
        Assert.Equal(White, d.Layers[0].Surface[0, 0]);
        d.History.Undo();
        d.History.Undo();
        Assert.Equal(Red, d.Layers[1].Surface[0, 0]);
    }

    [Fact]
    public void Layer_operations_invalidate_the_canvas_and_cancel_an_unfinished_edit()
    {
        var d = new Document(4, 4);
        var edit = d.BeginEdit("Stroke");
        edit.Touch(new RectI(0, 0, 1, 1));
        edit.Target[0, 0] = Red;
        var areas = new List<RectI>();
        d.Invalidated += areas.Add;

        d.AddLayer();
        edit.Commit();

        Assert.Equal(default, d.Layers[0].Surface[0, 0]);
        Assert.Contains(new RectI(0, 0, 4, 4), areas);
        Assert.Single(d.History.Entries);
    }
}
