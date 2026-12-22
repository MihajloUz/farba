using Palitra.Core;
using Xunit;
using static Palitra.Core.Tests.TestImages;

namespace Palitra.Core.Tests;

public class ImageOperationTests
{
    private static Document Patterned(int w = 5, int h = 3)
    {
        var d = new Document(w, h);
        Pattern(d.Layers[0].Surface);
        d.AddLayer();
        d.Layers[1].Surface[1, 0] = Red;
        return d;
    }

    /// <summary>Runs an operation, then checks that undo and redo restore both states exactly.</summary>
    private static void AssertUndoable(Document d, Action<Document> operation)
    {
        var before = State(d);
        operation(d);
        var after = State(d);
        d.History.Undo();
        Assert.Equal(before, State(d));
        d.History.Redo();
        Assert.Equal(after, State(d));
    }

    private static string State(Document d) =>
        $"{d.Width}x{d.Height} " + string.Join("|", d.Layers.Select(l =>
            $"{l.Surface.Width}x{l.Surface.Height}:{string.Join(";", Pixels(l.Surface))}"));

    [Fact]
    public void Every_image_operation_undoes_and_redoes()
    {
        Action<Document>[] operations =
        [
            d => { d.Select(Box(d, 1, 1, 3, 2), CombineMode.Replace); d.History.Undo(); d.History.Redo(); d.CropToSelection(); },
            d => d.Resize(10, 7, Resampling.Bicubic),
            d => d.Resize(2, 2, Resampling.Nearest),
            d => d.ResizeCanvas(8, 6, Anchor.Center, White),
            d => d.ResizeCanvas(2, 2, Anchor.BottomRight, White),
            d => d.Rotate(Rotation.Clockwise90),
            d => d.Rotate(Rotation.CounterClockwise90),
            d => d.Rotate(Rotation.Half),
            d => d.Flip(FlipAxis.Horizontal),
            d => d.Flip(FlipAxis.Vertical),
        ];
        foreach (var operation in operations) AssertUndoable(Patterned(), operation);
    }

    private static SelectionMask Box(Document d, int left, int top, int width, int height)
    {
        var mask = new SelectionMask(d.Width, d.Height);
        for (int y = top; y < top + height; y++)
            for (int x = left; x < left + width; x++)
                mask[x, y] = 255;
        return mask;
    }

    [Fact]
    public void Crop_keeps_the_selected_pixels()
    {
        var d = Patterned();
        var expected = d.Layers[0].Surface[2, 1];
        d.Select(Box(d, 2, 1, 3, 2), CombineMode.Replace);
        d.CropToSelection();
        Assert.Equal((3, 2), (d.Width, d.Height));
        Assert.Equal(expected, d.Layers[0].Surface[0, 0]);
    }

    [Fact]
    public void Crop_without_a_selection_does_nothing()
    {
        var d = new Document(5, 3);
        d.CropToSelection();
        Assert.Equal((5, 3), (d.Width, d.Height));
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void Crop_to_selection_clears_unselected_pixels_and_deselects()
    {
        var d = new Document(4, 4);
        Fill(d.Layers[0].Surface, Red);
        var diagonal = new SelectionMask(4, 4);
        diagonal[1, 1] = diagonal[2, 2] = 255;
        d.Select(diagonal, CombineMode.Replace);

        d.CropToSelection();

        Assert.Equal((2, 2), (d.Width, d.Height));
        Assert.Equal(Red, d.Layers[0].Surface[0, 0]);
        Assert.Equal(0, d.Layers[0].Surface[1, 0].A);
        Assert.True(d.Selection.IsEmpty);
        d.History.Undo();
        Assert.Equal(new RectI(1, 1, 2, 2), d.Selection.Bounds);
        Assert.Equal(Red, d.Layers[0].Surface[1, 0]);
    }

    [Fact]
    public void Canvas_size_places_the_image_by_anchor_and_fills_only_the_bottom_layer()
    {
        var d = Patterned(2, 2);
        var corner = d.Layers[0].Surface[0, 0];
        d.ResizeCanvas(4, 4, Anchor.BottomRight, White);
        Assert.Equal(corner, d.Layers[0].Surface[2, 2]);
        Assert.Equal(White, d.Layers[0].Surface[0, 0]);
        Assert.Equal(default, d.Layers[1].Surface[0, 0]);
        Assert.Equal(Red, d.Layers[1].Surface[3, 2]);
    }

    [Fact]
    public void Rotate_moves_pixels_the_right_way()
    {
        var d = new Document(3, 2);
        d.Layers[0].Surface[0, 0] = Red;
        d.Rotate(Rotation.Clockwise90);
        Assert.Equal((2, 3), (d.Width, d.Height));
        Assert.Equal(Red, d.Layers[0].Surface[1, 0]);
        d.Rotate(Rotation.CounterClockwise90);
        Assert.Equal(Red, d.Layers[0].Surface[0, 0]);
        d.Rotate(Rotation.Half);
        Assert.Equal(Red, d.Layers[0].Surface[2, 1]);
    }

    [Theory]
    [InlineData(Resampling.Nearest)]
    [InlineData(Resampling.Bilinear)]
    [InlineData(Resampling.Bicubic)]
    public void Resize_keeps_a_flat_color(Resampling mode)
    {
        var flat = new Document(3, 3);
        Fill(flat.Layers[0].Surface, Blue);
        flat.Resize(17, 2, mode);
        Assert.All(Pixels(flat.Layers[0].Surface), px => Assert.Equal(Blue, px));
    }

    [Fact]
    public void Resize_ignores_the_color_of_transparent_pixels()
    {
        var d = new Document(2, 1);
        d.Layers[0].Surface[0, 0] = Red;
        d.Layers[0].Surface[1, 0] = new Bgra(0, 255, 0, 0);
        d.Resize(1, 1, Resampling.Bilinear);
        var p = d.Layers[0].Surface[0, 0];
        Assert.Equal((255, 0, 0), (p.R, p.G, p.B));
        Assert.InRange(p.A, 127, 128);
    }

    [Theory]
    [InlineData(1, 40000, 20000, 1)]
    [InlineData(40000, 1, 1, 20000)]
    public void Resizing_between_very_long_and_very_wide_works(int w, int h, int newWidth, int newHeight)
    {
        var d = new Document(w, h);
        Fill(d.Layers[0].Surface, Blue);
        d.Resize(newWidth, newHeight, Resampling.Bilinear);
        Assert.All(Pixels(d.Layers[0].Surface), px => Assert.Equal(Blue, px));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, -1)]
    [InlineData(70000, 5)]
    public void Impossible_sizes_are_rejected(int w, int h)
    {
        var d = new Document(5, 5);
        Assert.Throws<ArgumentOutOfRangeException>(() => d.Resize(w, h, Resampling.Bilinear));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.ResizeCanvas(w, h, Anchor.Center, White));
    }
}

public class MixedHistoryTests
{
    [Fact]
    public void Every_step_of_a_long_session_undoes_and_redoes_exactly()
    {
        var d = new Document(5, 3);
        Action[] steps =
        [
            () => d.AddLayer(),
            () => TestImages.Paint(d, 1, 0, TestImages.Red),
            () => d.Rotate(Rotation.Clockwise90),
            () => TestImages.Paint(d, 0, 4, TestImages.Blue),
            () => d.Flip(FlipAxis.Horizontal),
            () => d.ResizeCanvas(2, 3, Anchor.Left, TestImages.White),
            () => d.Rotate(Rotation.Half),
            () => d.MergeLayerDown(1),
            () => d.Rotate(Rotation.CounterClockwise90),
        ];

        string State() => $"{d.Width}x{d.Height} " + string.Join("|",
            d.Layers.Select(l => string.Join(";", TestImages.Pixels(l.Surface))));

        var states = new List<string> { State() };
        foreach (var step in steps)
        {
            step();
            states.Add(State());
        }

        for (int i = steps.Length - 1; i >= 0; i--)
        {
            d.History.Undo();
            Assert.Equal(states[i], State());
        }
        for (int i = 1; i <= steps.Length; i++)
        {
            d.History.Redo();
            Assert.Equal(states[i], State());
        }
    }
}
