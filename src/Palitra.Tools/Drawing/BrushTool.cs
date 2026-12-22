using Palitra.Core;

namespace Palitra.Tools.Drawing;

public sealed class BrushTool(ToolContext context) : StrokeTool(context)
{
    public override string Id => "brush";
    private protected override string EntryName => "Brush";

    private protected override PixelPaint Paint(ToolInput press, StrokeBuffer buffer)
    {
        var paint = ColorPaint.For(Context, press.Secondary);
        return (_, _, under, strength) => paint(under, strength);
    }

    /// <summary>Spacing up to this is drawn as one continuous shape.</summary>
    private const double Continuous = 0.15;

    private double _untilStamp;

    private protected override bool CanSmooth => true;

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, StrokePoint from, StrokePoint to)
    {
        if (Context.Spacing <= Continuous)
        {
            Tip.Stroke(edit, buffer, Context, from, to);
            return;
        }
        double length = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
        if (IsStart) _untilStamp = 0;
        else if (length == 0) return;
        while (_untilStamp <= length)
        {
            var at = from.Toward(to, length == 0 ? 0 : _untilStamp / length);
            Tip.Stroke(edit, buffer, Context, at, at);
            // A share of the size just painted, which pressure may have reduced.
            _untilStamp += Math.Max(1, Context.Spacing * Tip.Size(Context, at));
        }
        _untilStamp -= length;
    }
}
