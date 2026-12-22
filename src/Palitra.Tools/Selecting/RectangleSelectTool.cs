using Palitra.Core;

namespace Palitra.Tools.Selecting;

/// <summary>
/// Selects whole pixels in a rectangle: any size (Shift makes a square), a fixed ratio, or a
/// fixed size that follows the pointer.
/// </summary>
public sealed class RectangleSelectTool(ToolContext context) : BoxSelectionTool(context)
{
    public override string Id => "select-rectangle";

    private protected override void Start(ToolInput input)
    {
        base.Start(input);
        if (Context.RectangleSizing == RectangleSizing.FixedSize) Extend(input);
    }

    private protected override void Extend(ToolInput input)
    {
        if (Context.RectangleSizing != RectangleSizing.FixedSize) base.Extend(input);
        else
            SetBox(Math.Round(input.X), Math.Round(input.Y),
                Math.Round(Context.RectangleWidth), Math.Round(Context.RectangleHeight));
    }

    private protected override (double Dx, double Dy) Size(ToolInput input, double dx, double dy)
    {
        if (Context.RectangleSizing != RectangleSizing.FixedRatio) return base.Size(input, dx, dy);
        double w = Context.RectangleWidth, h = Context.RectangleHeight;
        double scale = Math.Max(Math.Abs(dx) / w, Math.Abs(dy) / h);
        return (Math.CopySign(Math.Round(scale * w), dx), Math.CopySign(Math.Round(scale * h), dy));
    }

    private protected override IReadOnlyList<(double X, double Y)> Shape(
        double left, double top, double right, double bottom) =>
        [(left, top), (right, top), (right, bottom), (left, bottom)];
}
