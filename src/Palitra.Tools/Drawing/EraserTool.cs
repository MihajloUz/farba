using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Lowers alpha with the brush tip. The alpha of the button's color sets the strength.
/// </summary>
public sealed class EraserTool(
    ToolContext context,
    Func<string, IEditTransaction>? begin = null,
    Func<int, int, byte>? coverage = null) : StrokeTool(context, begin, coverage)
{
    public override string Id => "eraser";
    private protected override string EntryName => "Eraser";

    private protected override Func<Bgra, float, Bgra> Paint(bool secondary)
    {
        float alpha = (secondary ? Context.Secondary : Context.Primary).A / 255f;
        return (under, strength) =>
        {
            byte left = PixelMath.Round(under.A * (1 - strength * alpha));
            return left == 0 ? default : under with { A = left };
        };
    }

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, double x0, double y0, double x1, double y1) =>
        RoundTip.Sweep(edit, buffer, Context, x0, y0, x1, y1);
}
