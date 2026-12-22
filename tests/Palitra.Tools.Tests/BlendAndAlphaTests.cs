using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class BlendAndAlphaTests
{
    private static Bgra Gray(byte v, byte a = 255) => new(v, v, v, a);

    private readonly Canvas _canvas = new();

    public BlendAndAlphaTests()
    {
        for (int y = 0; y < 10; y++) _canvas.Surface.Row(y).Fill(Gray(200));
        _canvas.Context.Primary = Gray(100);
        _canvas.Context.BrushSize = 3;
    }

    [Theory]
    [InlineData("pencil")]
    [InlineData("brush")]
    [InlineData("fill")]
    public void Painting_uses_the_tool_blend_mode(string id)
    {
        _canvas.Context.BlendMode = BlendMode.Multiply;
        ITool tool = id switch
        {
            "pencil" => new PencilTool(_canvas.Context),
            "brush" => new BrushTool(_canvas.Context),
            _ => new FillTool(_canvas.Context),
        };

        Drag(tool, 5.5, 5.5, 8.5, 5.5);

        Assert.Equal(Gray(78), _canvas.Surface[6, 5]);
    }

    [Fact]
    public void Overwrite_ignores_the_blend_mode()
    {
        _canvas.Context.BlendMode = BlendMode.Multiply;
        _canvas.Context.Overwrite = true;

        Drag(new PencilTool(_canvas.Context), 5.5, 5.5, 8.5, 5.5);

        Assert.Equal(Gray(100), _canvas.Surface[6, 5]);
    }

    [Fact]
    public void A_new_blend_mode_repaints_the_live_fill()
    {
        new FillTool(_canvas.Context).PointerDown(At(5, 5));

        _canvas.Context.BlendMode = BlendMode.Multiply;

        Assert.Equal(Gray(78), _canvas.Surface[6, 5]);
    }

    [Theory]
    [InlineData(ToleranceAlpha.Premultiplied, 2)]
    [InlineData(ToleranceAlpha.Straight, 1)]
    public void Tolerance_alpha_decides_whether_hidden_colors_count(ToleranceAlpha alpha, int filled)
    {
        _canvas.Surface[0, 0] = new Bgra(10, 20, 30, 0);
        _canvas.Surface[1, 0] = new Bgra(200, 100, 50, 0);
        _canvas.Context.Tolerance = 0;
        _canvas.Context.ToleranceAlpha = alpha;

        new FillTool(_canvas.Context).PointerDown(At(0, 0));

        Assert.Equal(filled, _canvas.Count(p => p == Gray(100)));
    }
}
