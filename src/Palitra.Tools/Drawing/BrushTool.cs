using Palitra.Core;

namespace Palitra.Tools.Drawing;

public sealed class BrushTool(
    ToolContext context,
    Func<string, IEditTransaction>? begin = null,
    Func<int, int, byte>? coverage = null) : StrokeTool(context, begin, coverage)
{
    public override string Id => "brush";
    private protected override string EntryName => "Brush";

    private protected override Func<Bgra, float, Bgra> Paint(bool secondary)
    {
        var color = secondary ? Context.Secondary : Context.Primary;
        return (under, strength) => PixelMath.Over(under, color, strength);
    }

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, double x0, double y0, double x1, double y1) =>
        RoundTip.Sweep(edit, buffer, Context, x0, y0, x1, y1);
}
