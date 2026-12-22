using Palitra.Core;
using Xunit;
using static Palitra.Core.Tests.TestImages;

namespace Palitra.Core.Tests;

public class SelectionTests
{
    private static SelectionMask Mask(Document d, RectI area)
    {
        var mask = new SelectionMask(d.Width, d.Height);
        area = area.Intersect(new RectI(0, 0, d.Width, d.Height));
        for (int y = area.Y; y < area.Y + area.Height; y++)
            for (int x = area.X; x < area.X + area.Width; x++)
                mask[x, y] = 255;
        return mask;
    }

    private static void Select(Document d, RectI area, CombineMode mode) => d.Select(Mask(d, area), mode);

    /// <summary>Selected pixels of a 6x1 canvas, as '#' and '.'.</summary>
    private static string Line(Document d) =>
        string.Concat(Enumerable.Range(0, 6).Select(x => d.Selection.Coverage(x, 0) == 255 ? '#' : '.'));

    [Fact]
    public void Empty_selection_covers_everything()
    {
        var d = new Document(6, 1);
        Assert.True(d.Selection.IsEmpty);
        Assert.Equal("######", Line(d));
    }

    [Theory]
    [InlineData(CombineMode.Replace, "..###.")]
    [InlineData(CombineMode.Add, "#####.")]
    [InlineData(CombineMode.Subtract, "##....")]
    [InlineData(CombineMode.Intersect, "..#...")]
    [InlineData(CombineMode.Xor, "##.##.")]
    public void Modes_combine_with_the_existing_selection(CombineMode mode, string expected)
    {
        var d = new Document(6, 1);
        Select(d, new RectI(0, 0, 3, 1), CombineMode.Replace);
        Select(d, new RectI(2, 0, 3, 1), mode);
        Assert.Equal(expected, Line(d));
    }

    [Fact]
    public void Bounds_are_tight_and_outside_the_canvas_is_not_selected()
    {
        var d = new Document(10, 10);
        var mask = new SelectionMask(10, 10);
        mask[3, 4] = 128;
        mask[3, 6] = 128;
        d.Select(mask, CombineMode.Replace);
        mask[9, 9] = 255;

        Assert.Equal(new RectI(3, 4, 1, 3), d.Selection.Bounds);
        Assert.Equal(128, d.Selection.Coverage(3, 4));
        Assert.Equal(0, d.Selection.Coverage(9, 9));
        Assert.Equal(0, d.Selection.Coverage(-1, 4));
        Assert.Equal(0, d.Selection.Coverage(3, 10));
    }

    [Fact]
    public void A_mask_of_another_size_is_refused() =>
        Assert.Throws<ArgumentException>(() => new Document(6, 1).Select(new SelectionMask(5, 1), CombineMode.Replace));

    [Fact]
    public void Select_all_deselect_and_invert()
    {
        var d = new Document(6, 1);
        d.InvertSelection();
        Assert.True(d.Selection.IsEmpty);
        Select(d, new RectI(0, 0, 2, 1), CombineMode.Replace);
        d.InvertSelection();
        Assert.Equal("..####", Line(d));
        d.SelectAll();
        Assert.Equal(new RectI(0, 0, 6, 1), d.Selection.Bounds);
        d.Deselect();
        Assert.True(d.Selection.IsEmpty);
    }

    [Fact]
    public void Selection_changes_can_be_undone_and_change_no_pixels()
    {
        var d = new Document(6, 1);
        Pattern(d.Layers[0].Surface);
        var pixels = Pixels(d.Layers[0].Surface);
        int changes = 0;
        d.SelectionChanged += () => changes++;

        Select(d, new RectI(0, 0, 2, 1), CombineMode.Replace);
        Select(d, new RectI(4, 0, 2, 1), CombineMode.Add);
        d.History.Undo();
        Assert.Equal("##....", Line(d));
        d.History.Undo();
        Assert.True(d.Selection.IsEmpty);
        d.History.Redo();
        Assert.Equal("##....", Line(d));
        Assert.Equal(5, changes);
        Assert.Equal(pixels, Pixels(d.Layers[0].Surface));
    }

    [Fact]
    public void A_selection_that_does_not_change_adds_no_entry()
    {
        var d = new Document(6, 1);
        d.Deselect();
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void Selection_made_inside_an_edit_is_one_entry_with_the_pixels()
    {
        var d = new Document(6, 1);
        Select(d, new RectI(0, 0, 1, 1), CombineMode.Replace);
        using (var edit = d.BeginEdit("Move pixels"))
        {
            edit.Touch(new RectI(3, 0, 1, 1));
            edit.Target[3, 0] = Red;
            Select(d, new RectI(3, 0, 1, 1), CombineMode.Replace);
            edit.Commit();
        }
        Assert.Equal(2, d.History.Entries.Count);
        d.History.Undo();
        Assert.Equal("#.....", Line(d));
        Assert.Equal(default, d.Layers[0].Surface[3, 0]);
        d.History.Redo();
        Assert.Equal("...#..", Line(d));
        Assert.Equal(Red, d.Layers[0].Surface[3, 0]);
    }

    [Fact]
    public void Cancelled_edit_restores_the_selection()
    {
        var d = new Document(6, 1);
        using (d.BeginEdit("Move selection")) Select(d, new RectI(3, 0, 1, 1), CombineMode.Replace);
        Assert.True(d.Selection.IsEmpty);
        Assert.Empty(d.History.Entries);
    }
}
