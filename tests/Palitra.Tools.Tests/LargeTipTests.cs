using Palitra.Core;
using Palitra.Tools.Drawing;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class LargeTipTests
{
    private static ToolInput Press(double x, double y, float pressure) =>
        new(x, y, false, false, false, false, pressure);

    private static Canvas Setup(BrushTip tip, int size, int width, int height)
    {
        var canvas = new Canvas(width, height);
        canvas.Context.BrushTip = tip;
        canvas.Context.BrushSize = size;
        canvas.Context.SmoothPath = false;
        return canvas;
    }

    // Pixel distance from a tip centred at (x, y).
    private static double Away(BrushTip tip, double x, double y, int px, int py) =>
        tip == BrushTip.Square
            ? Math.Max(Math.Abs(px + 0.5 - x), Math.Abs(py + 0.5 - y))
            : Math.Sqrt(Math.Pow(px + 0.5 - x, 2) + Math.Pow(py + 0.5 - y, 2));

    [Theory]
    [InlineData(BrushTip.Round, 20, 30, 0.2f, 130, 90, 1f)]
    [InlineData(BrushTip.Round, 120, 70, 1f, 30, 40, 0.3f)]
    [InlineData(BrushTip.Round, 60, 60, 0.1f, 66, 60, 1f)] // the big end swallows the small one
    [InlineData(BrushTip.Square, 20, 30, 0.2f, 130, 90, 1f)]
    [InlineData(BrushTip.Square, 120, 70, 1f, 30, 40, 0.3f)]
    [InlineData(BrushTip.Square, 60, 60, 0.1f, 66, 60, 1f)]
    public void A_pressure_change_paints_the_tapered_shape(
        BrushTip tip, double x0, double y0, float p0, double x1, double y1, float p1)
    {
        var canvas = Setup(tip, 60, 160, 130);
        canvas.Context.PressureChangesSize = true;
        canvas.Context.Hardness = 1;
        canvas.Context.Antialias = false;
        var tool = new BrushTool(canvas.Context);

        tool.PointerDown(Press(x0, y0, p0));
        tool.PointerUp(Press(x1, y1, p1));

        for (int py = 0; py < 130; py++)
            for (int px = 0; px < 160; px++)
            {
                // How far inside the nearest of many tips along the way; negative is outside.
                double inside = Enumerable.Range(0, 401).Max(i =>
                {
                    double t = i / 400.0, radius = 30 * (p0 + (p1 - p0) * t);
                    return radius - Away(tip, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, px, py);
                });
                if (inside > 0.8) Assert.True(canvas.Surface[px, py].A == 255, $"hole at {px},{py}");
                if (inside < -0.8) Assert.True(canvas.Surface[px, py].A == 0, $"spill at {px},{py}");
            }
    }

    // The middle of a row is filled without measuring it; it must still match.
    [Theory]
    [InlineData(BrushTip.Round, 0.0)]
    [InlineData(BrushTip.Round, 0.75)]
    [InlineData(BrushTip.Square, 0.5)]
    [InlineData(BrushTip.Square, 1.0)]
    public void Soft_edges_and_solid_middle_match_the_distance_to_the_path(BrushTip tip, double hardness)
    {
        const double x0 = 40.3, y0 = 45.7, x1 = 150.9, y1 = 95.2, radius = 30;
        var canvas = Setup(tip, 60, 200, 150);
        canvas.Context.Hardness = hardness;
        var tool = new BrushTool(canvas.Context);

        tool.PointerDown(Press(x0, y0, 1));
        tool.PointerUp(Press(x1, y1, 1));

        double inner = Math.Max(0, Math.Min(radius * hardness, radius - 0.5));
        for (int py = 0; py < 150; py++)
            for (int px = 0; px < 200; px++)
            {
                double distance = Enumerable.Range(0, 2001)
                    .Min(i => Away(tip, x0 + (x1 - x0) * i / 2000, y0 + (y1 - y0) * i / 2000, px, py));
                double expected = Math.Clamp((radius + 0.5 - distance) / (radius + 0.5 - inner), 0, 1) * 255;
                // The sampled distance can only be too long, by a few levels on a hard edge.
                Assert.InRange(canvas.Surface[px, py].A, expected - 2, expected + 8);
            }
    }

    // Splitting a pressure change into full sweeps took over 300 ms a move here.
    [Fact]
    public void A_huge_square_brush_with_changing_pressure_keeps_up()
    {
        var canvas = Setup(BrushTip.Square, 500, 2000, 1500);
        canvas.Context.PressureChangesSize = true;
        var tool = new BrushTool(canvas.Context);
        tool.PointerDown(Press(400, 700, 0.5f));
        var clock = new System.Diagnostics.Stopwatch();
        var times = new List<double>();
        for (int i = 1; i <= 9; i++)
        {
            clock.Restart();
            tool.PointerMove(Press(400 + i * 5, 700, i % 2 == 0 ? 0.55f : 0.8f));
            times.Add(clock.Elapsed.TotalMilliseconds);
        }
        tool.Cancel();
        times.Sort();

        Assert.True(times[4] < 100, $"{times[4]:F0} ms a move");
    }
}
