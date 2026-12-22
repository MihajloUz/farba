using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>Selects whole pixels in a rectangle. Shift makes it square.</summary>
public sealed class RectangleSelectTool(ToolContext context) : BoxSelectionTool(context)
{
    public override string Id => "select-rectangle";

    private protected override IReadOnlyList<(double X, double Y)> Shape(
        double left, double top, double right, double bottom) =>
        [(left, top), (right, top), (right, bottom), (left, bottom)];
}
