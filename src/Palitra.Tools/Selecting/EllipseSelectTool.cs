using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>Selects the ellipse inside the dragged box. Shift makes it a circle.</summary>
public sealed class EllipseSelectTool(ToolContext context) : BoxSelectionTool(context)
{
    public override string Id => "select-ellipse";

    private protected override IReadOnlyList<(double X, double Y)> Shape(
        double left, double top, double right, double bottom)
    {
        double rx = (right - left) / 2, ry = (bottom - top) / 2;
        if (rx == 0 || ry == 0) return [];

        // A polygon with about one corner per two pixels of outline. A multiple of four
        // keeps the points where the curve touches the box.
        int count = 4 * (int)Math.Clamp(Math.Ceiling((rx + ry) / 2), 16, 2000);
        var points = new (double X, double Y)[count];
        for (int i = 0; i < count; i++)
        {
            double angle = i * 2 * Math.PI / count;
            points[i] = (left + rx + rx * Math.Cos(angle), top + ry + ry * Math.Sin(angle));
        }
        return points;
    }
}
