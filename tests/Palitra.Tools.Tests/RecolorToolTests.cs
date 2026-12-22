using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class RecolorToolTests
{
    private static readonly Bgra Blue = new(200, 40, 40, 255);
    private static readonly Bgra LighterBlue = new(210, 50, 50, 255);
    private static readonly Bgra Green = new(40, 180, 40, 255);

    private readonly Canvas _canvas = new(40, 10);
    private readonly RecolorTool _tool;

    public RecolorToolTests()
    {
        _canvas.Context.BrushSize = 40;
        _canvas.Context.Antialias = false;
        _canvas.Context.SmoothPath = false;
        _canvas.Context.Hardness = 1;
        _canvas.Context.Tolerance = 10;
        _canvas.Context.Primary = Green;
        _canvas.Context.Secondary = Red;
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 40; x++)
                _canvas.Surface[x, y] = x < 10 ? Blue : x < 20 ? LighterBlue : x < 30 ? Red : White;
        _tool = new RecolorTool(_canvas.Context);
    }

    private void Click(double x, bool secondary = false)
    {
        _tool.PointerDown(At(x, 5, secondary));
        _tool.PointerUp(At(x, 5, secondary));
    }

    [Fact]
    public void The_clicked_color_becomes_primary_and_shading_is_kept()
    {
        Click(5);

        Assert.Equal(Green, _canvas.Surface[5, 5]);
        // Ten lighter than the clicked color stays ten lighter than the new one.
        Assert.Equal(new Bgra(50, 190, 50, 255), _canvas.Surface[15, 5]);
        Assert.Equal(Red, _canvas.Surface[25, 5]);
        Assert.Equal(1, _canvas.Edits);
    }

    [Fact]
    public void The_right_button_paints_the_secondary_color()
    {
        Click(5, secondary: true);

        Assert.Equal(Red, _canvas.Surface[5, 5]);
    }

    [Fact]
    public void Sampling_the_other_color_replaces_it_wherever_the_drag_starts()
    {
        _canvas.Context.RecolorSampling = RecolorSampling.SecondaryColor;

        Click(35);

        Assert.Equal(Green, _canvas.Surface[25, 5]);
        Assert.Equal(Blue, _canvas.Surface[5, 5]);
        Assert.Equal(White, _canvas.Surface[35, 5]);
        Click(35, secondary: true);
        Assert.Equal(Red, _canvas.Surface[25, 5]);
    }

    [Fact]
    public void Zero_tolerance_takes_only_the_exact_color()
    {
        _canvas.Context.Tolerance = 0;

        Click(5);

        Assert.Equal(Green, _canvas.Surface[5, 5]);
        Assert.Equal(LighterBlue, _canvas.Surface[15, 5]);
    }

    [Fact]
    public void Only_the_brush_area_changes_and_undo_restores_it()
    {
        _canvas.Context.BrushSize = 4;

        Drag(_tool, 2, 5, 6, 5);

        Assert.Equal(Green, _canvas.Surface[4, 5]);
        Assert.Equal(Blue, _canvas.Surface[9, 5]);
        _canvas.Document.History.Undo();
        Assert.Equal(Blue, _canvas.Surface[4, 5]);
    }

    [Fact]
    public void Clicking_transparency_with_first_click_fills_it()
    {
        for (int y = 0; y < 10; y++) _canvas.Surface.Row(y)[..10].Clear();

        Click(5);

        Assert.Equal(Green, _canvas.Surface[5, 5]);
        Assert.Equal(LighterBlue, _canvas.Surface[15, 5]);
    }

    [Fact]
    public void A_click_outside_the_image_has_no_color_to_take()
    {
        _tool.PointerDown(At(-3, 5));
        _tool.PointerUp(At(5, 5));

        Assert.Equal(0, _canvas.Edits);
    }

    // A fully transparent pixel may still store a color, which nobody can see.
    [Theory]
    [InlineData(RecolorSampling.FirstClick)]
    [InlineData(RecolorSampling.SecondaryColor)]
    public void Transparent_pixels_take_the_new_color_whatever_they_hide(RecolorSampling sampling)
    {
        _canvas.Context.RecolorSampling = sampling;
        _canvas.Context.Primary = Red;
        _canvas.Context.Secondary = default;
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
                _canvas.Surface[x, y] = x < 10 ? default : new Bgra(255, 255, 255, 0);

        Click(5);

        Assert.Equal(Red, _canvas.Surface[5, 5]);
        Assert.Equal(Red, _canvas.Surface[15, 5]);
    }

    [Fact]
    public void Nearly_transparent_pixels_matched_as_transparent_take_the_new_color()
    {
        _canvas.Context.Primary = Red;
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
                _canvas.Surface[x, y] = x < 10 ? default : new Bgra(255, 255, 255, 10);

        Click(5);

        Assert.Equal(new Bgra(0, 0, 255, 255), _canvas.Surface[5, 5]);
        Assert.Equal(new Bgra(0, 0, 255, 255), _canvas.Surface[15, 5]);
    }

    [Fact]
    public void Partly_transparent_pixels_of_a_visible_color_keep_their_differences()
    {
        _canvas.Context.Primary = Green;
        _canvas.Context.Tolerance = 60;
        _canvas.Surface[15, 5] = LighterBlue with { A = 200 };

        Click(5);

        Assert.Equal(new Bgra(50, 190, 50, 200), _canvas.Surface[15, 5]);
    }
}
