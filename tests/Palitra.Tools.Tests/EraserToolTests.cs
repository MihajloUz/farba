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
    public void Either_button_lowers_alpha_and_keeps_color(bool secondary)
    {
        Drag(Tool(), 2.5, 5, 15.5, 5, secondary);

        Assert.Equal(new Bgra(0, 0, 255, 0), _canvas.Surface[8, 5]);
        Assert.Equal(Red, _canvas.Surface[8, 0]);
        Assert.True(Assert.Single(_canvas.Edits).Committed);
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
