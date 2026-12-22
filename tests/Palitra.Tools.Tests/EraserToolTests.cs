using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class EraserToolTests
{
    private readonly Canvas _canvas = new();

    public EraserToolTests()
    {
        for (int y = 0; y < 10; y++) _canvas.Surface.Row(y).Fill(Red);
        _canvas.Context.BrushSize = 4;
        _canvas.Context.Hardness = 1;
    }

    private EraserTool Tool() => new(_canvas.Context, _canvas.Begin, _canvas.Coverage);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fully_erased_pixels_become_transparent_black(bool secondary)
    {
        Drag(Tool(), 2.5, 5, 15.5, 5, secondary);

        Assert.Equal(Clear, _canvas.Surface[8, 5]);
        Assert.Equal(Red, _canvas.Surface[8, 0]);
        Assert.True(Assert.Single(_canvas.Edits).Committed);
    }

    [Theory]
    [InlineData(false, 204)]
    [InlineData(true, 153)]
    public void Strength_is_the_alpha_of_the_button_color(bool secondary, byte left)
    {
        _canvas.Context.Primary = new Bgra(0, 0, 0, 51);
        _canvas.Context.Secondary = new Bgra(0, 0, 0, 102);

        Drag(Tool(), 2.5, 5, 15.5, 5, secondary);

        Assert.Equal(Red with { A = left }, _canvas.Surface[8, 5]);
    }

    [Fact]
    public void Partial_selection_erases_partly()
    {
        _canvas.Selection = (_, _) => 51;

        Drag(Tool(), 2.5, 5, 15.5, 5);

        Assert.Equal(204, _canvas.Surface[8, 5].A);
    }

    [Fact]
    public void Cancel_restores_pixels()
    {
        var tool = Tool();
        tool.PointerDown(At(8, 5));

        tool.Cancel();

        Assert.Equal(200, _canvas.Count(p => p == Red));
    }
}
