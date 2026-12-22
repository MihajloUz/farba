using Palitra.Core;

namespace Palitra.Tools.Drawing;

public sealed class BrushTool(
    ToolContext context,
    Func<string, IEditTransaction>? begin = null,
    Func<int, int, byte>? coverage = null) : StrokeTool(context, begin, coverage)
{
    public override string Id => "brush";
    private protected override string EntryName => "Brush";

    private protected override Func<Bgra, float, Bgra> Paint(bool secondary) =>
        ColorPaint.For(Context, secondary);

    /// <summary>Spacing up to this is drawn as one continuous shape.</summary>
    private const double Continuous = 0.15;

    private double _untilStamp;

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, double x0, double y0, double x1, double y1)
    {
        if (Context.Spacing <= Continuous)
        {
            RoundTip.Sweep(edit, buffer, Context, x0, y0, x1, y1);
            return;
        }
        double step = Math.Max(1, Context.Spacing * Context.BrushSize);
        double length = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
        if (IsStart) _untilStamp = 0;
        else if (length == 0) return;
        for (; _untilStamp <= length; _untilStamp += step)
        {
            double t = length == 0 ? 0 : _untilStamp / length;
            double x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t;
            RoundTip.Sweep(edit, buffer, Context, x, y, x, y);
        }
        _untilStamp -= length;
    }
}
