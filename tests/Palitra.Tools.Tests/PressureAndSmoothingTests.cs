using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class PressureAndSmoothingTests
{
    private readonly Canvas _canvas = new(100, 60);

    public PressureAndSmoothingTests()
    {
        _canvas.Context.BrushSize = 20;
        _canvas.Context.Hardness = 1;
        _canvas.Context.Antialias = false;
        _canvas.Context.SmoothPath = false;
    }

    private static ToolInput Press(double x, double y, float pressure) =>
        new(x, y, false, false, false, false, pressure);

    private int Height(int x) => Enumerable.Range(0, 60).Count(y => _canvas.Surface[x, y] != Clear);

    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 20)]
    public void Pressure_scales_the_brush_only_when_switched_on(bool enabled, int height)
    {
        _canvas.Context.PressureChangesSize = enabled;
        var tool = new BrushTool(_canvas.Context);

        tool.PointerDown(Press(20, 30, 0.5f));
        tool.PointerUp(Press(80, 30, 0.5f));

        Assert.Equal(height, Height(50));
    }

    [Fact]
    public void Pressure_changes_gradually_along_a_segment()
    {
        _canvas.Context.PressureChangesSize = true;
        var tool = new BrushTool(_canvas.Context);

        tool.PointerDown(Press(10, 30, 0.2f));
        tool.PointerUp(Press(90, 30, 1f));

        Assert.InRange(Height(10), 4, 8);
        Assert.InRange(Height(50), 10, 16);
        Assert.InRange(Height(90), 18, 20);
    }

    private void Corner(ITool tool)
    {
        _canvas.Context.BrushSize = 1;
        tool.PointerDown(At(10.5, 10.5));
        tool.PointerMove(At(50.5, 10.5));
        tool.PointerMove(At(50.5, 50.5));
        tool.PointerUp(At(50.5, 50.5));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Smoothing_rounds_the_corners_of_the_path(bool smooth, bool cornerPainted)
    {
        _canvas.Context.SmoothPath = smooth;

        Corner(new BrushTool(_canvas.Context));

        Assert.Equal(cornerPainted, _canvas.Surface[50, 10] != Clear);
        Assert.NotEqual(Clear, _canvas.Surface[10, 10]);
        Assert.NotEqual(Clear, _canvas.Surface[50, 50]);
    }

    [Fact]
    public void Pencil_is_not_smoothed()
    {
        _canvas.Context.SmoothPath = true;

        Corner(new PencilTool(_canvas.Context));

        Assert.NotEqual(Clear, _canvas.Surface[50, 10]);
    }

    [Fact]
    public void Finish_draws_the_part_smoothing_was_holding_back()
    {
        _canvas.Context.SmoothPath = true;
        var tool = new BrushTool(_canvas.Context);
        tool.PointerDown(At(10, 30));
        tool.PointerMove(At(80, 30));
        Assert.Equal(0, Height(70));

        tool.Finish();

        Assert.Equal(20, Height(70));
    }

    // Spacing is a share of the size being painted, so a light stroke holds together too.
    [Fact]
    public void A_spaced_brush_stays_continuous_at_light_pressure()
    {
        _canvas.Context.PressureChangesSize = true;
        _canvas.Context.BrushSize = 100;
        _canvas.Context.Spacing = 0.25;
        var tool = new BrushTool(_canvas.Context);

        tool.PointerDown(Press(10, 30, 0.1f));
        tool.PointerUp(Press(90, 30, 0.1f));

        Assert.All(Enumerable.Range(10, 80), x => Assert.InRange(Height(x), 6, 10));
    }
}
