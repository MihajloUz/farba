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
        d.AddLayer("Top");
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
            d => d.Crop(new RectI(1, 1, 3, 2)),
            d => d.ResizeImage(10, 7),
            d => d.ResizeImage(2, 2, Resampling.Nearest),
            d => d.ResizeCanvas(8, 6, Anchor.Center, White),
            d => d.ResizeCanvas(2, 2, Anchor.BottomRight, White),
            d => d.Rotate(Rotation.Clockwise90),
            d => d.Rotate(Rotation.CounterClockwise90),
            d => d.Rotate(Rotation.Half),
            d => d.FlipImage(horizontal: true),
            d => d.FlipImage(horizontal: false),
        ];
        foreach (var operation in operations) AssertUndoable(Patterned(), operation);
    }

    [Fact]
    public void Crop_keeps_the_requested_pixels()
    {
        var d = Patterned();
        var expected = d.Layers[0].Surface[2, 1];
        d.Crop(new RectI(2, 1, 50, 50));
        Assert.Equal((3, 2), (d.Width, d.Height));
        Assert.Equal(expected, d.Layers[0].Surface[0, 0]);
    }

    [Fact]
    public void Crop_outside_the_canvas_does_nothing()
    {
        var d = new Document(5, 3);
        d.Crop(new RectI(10, 10, 2, 2));
        Assert.Equal((5, 3), (d.Width, d.Height));
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void Crop_to_selection_clears_unselected_pixels_and_deselects()
    {
        var d = new Document(4, 4);
        Fill(d.Layers[0].Surface, Red);
        d.Select("Select", new RectI(1, 1, 2, 2), (x, y) => x == y ? (byte)255 : (byte)0, SelectionMode.Replace);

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

    [Fact]
    public void Resize_keeps_a_flat_colour_and_ignores_the_colour_of_transparent_pixels()
    {
        var d = new Document(2, 1);
        d.Layers[0].Surface[0, 0] = Red;
        d.Layers[0].Surface[1, 0] = new Bgra(0, 255, 0, 0);
        d.ResizeImage(1, 1);
        var p = d.Layers[0].Surface[0, 0];
        Assert.Equal((255, 0, 0), (p.R, p.G, p.B));
        Assert.InRange(p.A, 127, 128);

        var flat = new Document(3, 3);
        Fill(flat.Layers[0].Surface, Blue);
        flat.ResizeImage(17, 2);
        Assert.All(Pixels(flat.Layers[0].Surface), px => Assert.Equal(Blue, px));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, -1)]
    [InlineData(70000, 5)]
    public void Impossible_sizes_are_rejected(int w, int h)
    {
        var d = new Document(5, 5);
        Assert.Throws<ArgumentOutOfRangeException>(() => d.ResizeImage(w, h));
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
            () => d.AddLayer("Top"),
            () => TestImages.Paint(d, 1, 0, TestImages.Red),
            () => d.Rotate(Rotation.Clockwise90),
            () => TestImages.Paint(d, 0, 4, TestImages.Blue),
            () => d.FlipImage(horizontal: true),
            () => d.Crop(new RectI(0, 1, 2, 3)),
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
