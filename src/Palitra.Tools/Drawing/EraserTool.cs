using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Lowers alpha with the brush tip. The alpha of the button's color sets the strength.
/// </summary>
public sealed class EraserTool(ToolContext context) : StrokeTool(context)
{
    public override string Id => "eraser";
    private protected override string EntryName => "Eraser";

    private protected override PixelPaint Paint(ToolInput press, StrokeBuffer buffer)
    {
        float alpha = (press.Secondary ? Context.Secondary : Context.Primary).A / 255f;
        return (_, _, under, strength) =>
        {
            byte left = PixelMath.Round(under.A * (1 - strength * alpha));
            return left == 0 ? default : under with { A = left };
        };
    }

    private protected override bool CanSmooth => true;

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, StrokePoint from, StrokePoint to) =>
        Tip.Stroke(edit, buffer, Context, from, to);
}
