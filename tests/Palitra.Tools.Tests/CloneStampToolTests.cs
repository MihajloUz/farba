using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class CloneStampToolTests
{
    private readonly Canvas _canvas = new(60, 20);
    private readonly CloneStampTool _tool;

    public CloneStampToolTests()
    {
        _canvas.Context.BrushSize = 1;
        _canvas.Context.Antialias = false;
        _canvas.Context.SmoothPath = false;
        _canvas.Context.Hardness = 1;
        _tool = new CloneStampTool(_canvas.Context);
    }

    // A color that tells which column it came from.
    private static Bgra Column(int x) => new((byte)x, 100, (byte)(200 - x), 255);

    private void Stripes(int count)
    {
        for (int x = 0; x < count; x++) _canvas.Surface[x, 5] = Column(x);
    }

    private void SetSource(double x, double y)
    {
        _tool.PointerDown(At(x, y, ctrl: true));
        _tool.PointerUp(At(x, y, ctrl: true));
    }

    [Fact]
    public void Ctrl_click_sets_the_source_and_paints_nothing()
    {
        Stripes(10);

        SetSource(3.5, 5.5);

        Assert.Equal(0, _canvas.Edits);
        var handle = Assert.Single(_tool.Overlay!.Handles);
        Assert.Equal((3.5, 5.5, HandleKind.CloneSource), (handle.X, handle.Y, handle.Kind));
        Assert.NotNull(((ITool)_tool).Overlay); // how the app reads it
    }

    [Fact]
    public void Without_a_source_a_drag_does_nothing()
    {
        Stripes(10);

        Drag(_tool, 20.5, 5.5, 25.5, 5.5);

        Assert.Equal(0, _canvas.Edits);
        Assert.Null(_tool.Overlay);
    }

    [Fact]
    public void A_drag_copies_from_the_source_as_one_step()
    {
        Stripes(10);
        SetSource(2.5, 5.5);

        Drag(_tool, 20.5, 5.5, 25.5, 5.5);

        for (int i = 0; i <= 5; i++) Assert.Equal(Column(2 + i), _canvas.Surface[20 + i, 5]);
        Assert.Equal(1, _canvas.Edits);
        _canvas.Document.History.Undo();
        Assert.Equal(Clear, _canvas.Surface[20, 5]);
    }

    [Fact]
    public void The_offset_stays_until_a_new_source_is_set()
    {
        Stripes(10);
        SetSource(2.5, 5.5);
        Drag(_tool, 20.5, 5.5, 21.5, 5.5);

        // 25 reads 18 to the left, as the first stroke did.
        Drag(_tool, 25.5, 5.5, 26.5, 5.5);

        Assert.Equal(Column(7), _canvas.Surface[25, 5]);
        SetSource(0.5, 5.5);
        Drag(_tool, 40.5, 5.5, 41.5, 5.5);
        Assert.Equal(Column(0), _canvas.Surface[40, 5]);
    }

    [Fact]
    public void Painting_over_its_own_source_does_not_repeat_the_copy()
    {
        Stripes(10);
        SetSource(0.5, 5.5);

        Drag(_tool, 4.5, 5.5, 30.5, 5.5);

        // Each pixel comes from the image as it was before the stroke.
        for (int i = 0; i < 10; i++) Assert.Equal(Column(i), _canvas.Surface[4 + i, 5]);
        Assert.Equal(Clear, _canvas.Surface[20, 5]);
    }

    [Fact]
    public void The_overlay_follows_the_point_being_read()
    {
        SetSource(2.5, 5.5);
        _tool.PointerDown(At(20.5, 8.5));
        _tool.PointerMove(At(30.5, 8.5));

        var handle = Assert.Single(_tool.Overlay!.Handles);

        Assert.Equal((12.5, 5.5), (handle.X, handle.Y));
    }

    [Fact]
    public void The_button_colors_alpha_sets_the_opacity()
    {
        for (int y = 0; y < 20; y++) _canvas.Surface.Row(y).Fill(Black);
        _canvas.Surface[2, 5] = White;
        _canvas.Context.Secondary = new Bgra(0, 0, 255, 51);
        SetSource(2.5, 5.5);

        _tool.PointerDown(At(20.5, 5.5, secondary: true));
        _tool.PointerUp(At(20.5, 5.5, secondary: true));

        Assert.Equal(new Bgra(51, 51, 51, 255), _canvas.Surface[20, 5]);
    }

    [Fact]
    public void It_can_copy_from_another_layer()
    {
        Stripes(10);
        SetSource(2.5, 5.5);
        _canvas.Document.AddLayer();
        _canvas.Document.ActiveLayerIndex = 1;

        Drag(_tool, 20.5, 5.5, 22.5, 5.5);

        Assert.Equal(Column(3), _canvas.Document.Layers[1].Surface[21, 5]);
        Assert.Equal(Clear, _canvas.Surface[21, 5]);
    }

    [Fact]
    public void A_removed_source_layer_or_a_smaller_image_does_not_throw()
    {
        Stripes(10);
        _canvas.Document.AddLayer();
        _canvas.Document.ActiveLayerIndex = 1;
        SetSource(50.5, 5.5);
        _canvas.Document.DeleteLayer(1);
        Drag(_tool, 20.5, 5.5, 22.5, 5.5);

        _canvas.Document.ResizeCanvas(30, 20, Anchor.TopLeft, default);
        Drag(_tool, 10.5, 5.5, 12.5, 5.5);

        Assert.Equal(Clear, _canvas.Document.Layers[0].Surface[11, 5]);
    }

    [Fact]
    public void Another_document_forgets_the_source()
    {
        SetSource(2.5, 5.5);
        _canvas.Context.Document = new Document(30, 30);

        Assert.Null(_tool.Overlay);
        Drag(_tool, 10, 10, 12, 10);

        Assert.False(_canvas.Context.Document.History.CanUndo);
    }
}
