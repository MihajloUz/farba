using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>Lowers alpha with the brush tip. Both buttons do the same.</summary>
public sealed class EraserTool(
    ToolContext context,
    Func<string, IEditTransaction>? begin = null,
    Func<int, int, byte>? coverage = null) : StrokeTool(context, begin, coverage)
{
    public override string Id => "eraser";
    private protected override string EntryName => "Eraser";

    private protected override Func<Bgra, float, Bgra> Paint(bool secondary) =>
        (under, strength) => under with { A = PixelMath.Round(under.A * (1 - strength)) };

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, double x0, double y0, double x1, double y1) =>
        RoundTip.Sweep(edit, buffer, Context, x0, y0, x1, y1);
}
