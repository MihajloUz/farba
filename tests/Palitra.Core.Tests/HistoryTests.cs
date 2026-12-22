using Palitra.Core;
using Xunit;
using static Palitra.Core.Tests.TestImages;

namespace Palitra.Core.Tests;

public class HistoryTests
{
    private static Document Patterned(int w = 150, int h = 100)
    {
        var d = new Document(w, h);
        Pattern(d.Layers[0].Surface);
        return d;
    }

    private static void Scribble(IEditTransaction edit, RectI area, Bgra color)
    {
        edit.Touch(area);
        for (int y = area.Y; y < area.Y + area.Height; y++)
            edit.Target.Row(y).Slice(area.X, area.Width).Fill(color);
    }

    [Fact]
    public void Undo_restores_exact_pixels_and_redo_reapplies()
    {
        var d = Patterned();
        var before = Pixels(d.Layers[0].Surface);
        using (var edit = d.BeginEdit("Stroke"))
        {
            Scribble(edit, new RectI(10, 10, 100, 80), Red);
            Scribble(edit, new RectI(60, 40, 90, 60), Blue);
            edit.Commit();
        }
        var after = Pixels(d.Layers[0].Surface);

        d.History.Undo();
        Assert.Equal(before, Pixels(d.Layers[0].Surface));
        d.History.Redo();
        Assert.Equal(after, Pixels(d.Layers[0].Surface));
        Assert.Equal("Stroke", Assert.Single(d.History.Entries).Name);
    }

    [Fact]
    public void Touch_outside_the_canvas_is_clipped()
    {
        var d = Patterned();
        using var edit = d.BeginEdit("Stroke");
        edit.Touch(new RectI(-50, -50, 500, 500));
        edit.Touch(new RectI(400, 400, 5, 5));
        edit.Target[0, 0] = Red;
        edit.Commit();
        d.History.Undo();
        Assert.Equal(new Bgra(0, 0, 0, 255), d.Layers[0].Surface[0, 0]);
    }

    [Fact]
    public void Dispose_without_commit_changes_neither_pixels_nor_history()
    {
        var d = Patterned();
        var before = Pixels(d.Layers[0].Surface);
        using (var edit = d.BeginEdit("Stroke")) Scribble(edit, new RectI(0, 0, 70, 70), Red);

        Assert.Equal(before, Pixels(d.Layers[0].Surface));
        Assert.Empty(d.History.Entries);
        Assert.False(d.IsDirty);
    }

    [Fact]
    public void Commit_that_touched_nothing_adds_no_entry()
    {
        var d = Patterned();
        using (var edit = d.BeginEdit("Click outside")) edit.Commit();
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void New_edit_clears_redo()
    {
        var d = new Document(4, 4);
        Paint(d, 0, 0, Red);
        d.History.Undo();
        Assert.True(d.History.CanRedo);
        Paint(d, 1, 1, Blue);

        Assert.False(d.History.CanRedo);
        Assert.Single(d.History.Entries);
        Assert.Equal(1, d.History.Position);
    }

    [Fact]
    public void Undone_entries_stay_listed_after_the_position()
    {
        var d = new Document(4, 4);
        Paint(d, 0, 0, Red);
        Paint(d, 1, 0, Red);
        d.History.Undo();
        Assert.Equal(2, d.History.Entries.Count);
        Assert.Equal(1, d.History.Position);
    }

    [Fact]
    public void Undo_with_nothing_to_undo_does_nothing()
    {
        var d = new Document(2, 2);
        d.History.Undo();
        d.History.Redo();
        Assert.False(d.History.CanUndo);
    }

    [Fact]
    public void Undo_during_an_unfinished_stroke_cancels_only_the_stroke()
    {
        var d = new Document(8, 8);
        Paint(d, 0, 0, Red);
        var edit = d.BeginEdit("Stroke");
        Scribble(edit, new RectI(2, 2, 3, 3), Blue);

        d.History.Undo();
        edit.Commit();
        edit.Dispose();

        Assert.Equal(default, d.Layers[0].Surface[2, 2]);
        Assert.Equal(Red, d.Layers[0].Surface[0, 0]);
        Assert.Equal(1, d.History.Position);
    }

    [Fact]
    public void Dirty_follows_the_saved_position()
    {
        var d = new Document(4, 4);
        Assert.False(d.IsDirty);
        Paint(d, 0, 0, Red);
        Assert.True(d.IsDirty);
        d.MarkSaved();
        Assert.False(d.IsDirty);
        d.History.Undo();
        Assert.True(d.IsDirty);
        d.History.Redo();
        Assert.False(d.IsDirty);
        d.History.Undo();
        Paint(d, 1, 1, Blue);
        Assert.True(d.IsDirty);
    }

    [Fact]
    public void Edits_report_the_invalidated_area_and_history_changes()
    {
        var d = new Document(100, 100);
        var areas = new List<RectI>();
        int changes = 0;
        d.Invalidated += areas.Add;
        d.History.Changed += () => changes++;

        Paint(d, 70, 80, Red);
        Assert.Contains(new RectI(70, 80, 1, 1), areas);
        areas.Clear();
        d.History.Undo();

        var dirty = areas.Aggregate((a, b) => a.Union(b));
        Assert.Equal(dirty, dirty.Union(new RectI(70, 80, 1, 1)));
        Assert.Equal(3, changes);
    }

    [Fact]
    public void A_cancelled_edit_cannot_write_to_the_layer_any_more()
    {
        var d = new Document(8, 8);
        var edit = d.BeginEdit("Stroke");
        Scribble(edit, new RectI(2, 2, 3, 3), Blue);
        d.History.Undo();

        Assert.Throws<InvalidOperationException>(() => edit.Touch(new RectI(0, 0, 1, 1)));
        Assert.Throws<InvalidOperationException>(() => edit.Target);
        edit.Commit();
        edit.Dispose();
        edit.Dispose();
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void A_committed_edit_cannot_write_to_the_layer_any_more()
    {
        var d = new Document(8, 8);
        var edit = d.BeginEdit("Stroke");
        edit.Commit();
        Assert.Throws<InvalidOperationException>(() => edit.Touch(new RectI(0, 0, 1, 1)));
        Assert.Throws<InvalidOperationException>(() => edit.Target);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Undo_is_offered_and_changes_reported_around_an_unfinished_edit(bool commit, bool paints)
    {
        var d = new Document(8, 8);
        int changes = 0;
        d.History.Changed += () => changes++;

        using (var edit = d.BeginEdit("Stroke"))
        {
            Assert.True(d.History.CanUndo);
            Assert.Equal(1, changes);
            if (paints) Scribble(edit, new RectI(0, 0, 2, 2), Red);
            if (commit) edit.Commit();
        }

        Assert.Equal(2, changes);
        Assert.Equal(commit && paints, d.History.CanUndo);
    }
}

/// <summary>Measures the whole heap, so no other test may run beside it.</summary>
[CollectionDefinition(nameof(MemoryTests), DisableParallelization = true)]
[Collection(nameof(MemoryTests))]
public class MemoryTests
{
    [Fact]
    public void A_full_canvas_stroke_keeps_one_copy_of_the_pixels()
    {
        var d = new Document(2000, 1500);
        const long layerBytes = 2000L * 1500 * 4;
        long before = GC.GetTotalMemory(forceFullCollection: true);
        using (var edit = d.BeginEdit("Stroke"))
        {
            edit.Touch(new RectI(0, 0, 2000, 1500));
            Fill(edit.Target, Red);
            edit.Commit();
        }
        long kept = GC.GetTotalMemory(forceFullCollection: true) - before;

        Assert.InRange(kept, layerBytes / 2, layerBytes * 3 / 2);
        for (int i = 0; i < 3; i++)
        {
            d.History.Undo();
            Assert.Equal(default, d.Layers[0].Surface[1999, 1499]);
            d.History.Redo();
            Assert.Equal(Red, d.Layers[0].Surface[1999, 1499]);
        }
        GC.KeepAlive(d);
    }
}
