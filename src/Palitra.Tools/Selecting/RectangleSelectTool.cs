using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>Selects whole pixels in a rectangle. Shift makes it square.</summary>
public sealed class RectangleSelectTool(ToolContext context) : DragSelectionTool(context)
{
    private double _startX, _startY, _endX, _endY;

    public override string Id => "select-rectangle";

    private protected override void Start(ToolInput input)
    {
        (_startX, _startY) = (Math.Round(input.X), Math.Round(input.Y));
        (_endX, _endY) = (_startX, _startY);
    }

    private protected override void Extend(ToolInput input)
    {
        double dx = Math.Round(input.X) - _startX, dy = Math.Round(input.Y) - _startY;
        if (input.Shift)
        {
            double side = Math.Max(Math.Abs(dx), Math.Abs(dy));
            (dx, dy) = (Math.CopySign(side, dx), Math.CopySign(side, dy));
        }
        (_endX, _endY) = (_startX + dx, _startY + dy);
    }

    private protected override IReadOnlyList<(double X, double Y)> Outline()
    {
        double left = Math.Min(_startX, _endX), right = Math.Max(_startX, _endX);
        double top = Math.Min(_startY, _endY), bottom = Math.Max(_startY, _endY);
        return [(left, top), (right, top), (right, bottom), (left, bottom)];
    }
}
