using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>Selects a freehand shape, closed by a straight line back to the start.</summary>
public sealed class LassoSelectTool(ToolContext context) : DragSelectionTool(context)
{
    private readonly List<(double X, double Y)> _points = [];

    public override string Id => "select-lasso";

    private protected override void Start(ToolInput input)
    {
        _points.Clear();
        _points.Add((input.X, input.Y));
    }

    private protected override void Extend(ToolInput input)
    {
        var (x, y) = _points[^1];
        if (Math.Abs(input.X - x) >= 1 || Math.Abs(input.Y - y) >= 1)
            _points.Add((input.X, input.Y));
    }

    private protected override void Shift(double dx, double dy)
    {
        for (int i = 0; i < _points.Count; i++)
            _points[i] = (_points[i].X + dx, _points[i].Y + dy);
    }

    // A copy: the app may hold an overlay while the path keeps growing.
    private protected override IReadOnlyList<(double X, double Y)> Outline() => [.. _points];
}
