using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>Shapes dragged from one corner to the other. Shift keeps both sides equal.</summary>
public abstract class BoxSelectionTool : DragSelectionTool
{
    private double _startX, _startY, _endX, _endY;

    private protected BoxSelectionTool(ToolContext context) : base(context) { }

    private protected override void Start(ToolInput input)
    {
        (_startX, _startY) = (Math.Round(input.X), Math.Round(input.Y));
        (_endX, _endY) = (_startX, _startY);
    }

    private protected override void Shift(double dx, double dy)
    {
        (_startX, _startY) = (_startX + dx, _startY + dy);
        (_endX, _endY) = (_endX + dx, _endY + dy);
    }

    /// <summary>The corner opposite the start, for a drag of (dx, dy) from it.</summary>
    private protected virtual (double Dx, double Dy) Size(ToolInput input, double dx, double dy)
    {
        if (!input.Shift) return (dx, dy);
        double side = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return (Math.CopySign(side, dx), Math.CopySign(side, dy));
    }

    /// <summary>Places the box by its two corners.</summary>
    private protected void SetBox(double left, double top, double width, double height)
    {
        (_startX, _startY) = (left, top);
        (_endX, _endY) = (left + width, top + height);
    }

    private protected override void Extend(ToolInput input)
    {
        double dx = Math.Round(input.X) - _startX, dy = Math.Round(input.Y) - _startY;
        (dx, dy) = Size(input, dx, dy);
        (_endX, _endY) = (_startX + dx, _startY + dy);
    }

    private protected override IReadOnlyList<(double X, double Y)> Outline() =>
        Shape(Math.Min(_startX, _endX), Math.Min(_startY, _endY),
            Math.Max(_startX, _endX), Math.Max(_startY, _endY));

    private protected abstract IReadOnlyList<(double X, double Y)> Shape(
        double left, double top, double right, double bottom);
}
