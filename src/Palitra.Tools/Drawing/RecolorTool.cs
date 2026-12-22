using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>
/// Changes one color into another under the brush. The left button paints the primary color,
/// the right the secondary. What gets replaced is the color first clicked, or the other color
/// slot. Differences from it are kept, so shading survives.
/// </summary>
public sealed class RecolorTool(ToolContext context) : StrokeTool(context)
{
    public override string Id => "recolor";
    private protected override string EntryName => "Recolor";
    private protected override bool CanSmooth => true;

    private protected override bool Starts(ToolInput press)
    {
        if (Context.RecolorSampling == RecolorSampling.SecondaryColor) return true;
        var document = Context.Document;
        return press.X >= 0 && press.Y >= 0 && press.X < document.Width && press.Y < document.Height;
    }

    private protected override PixelPaint Paint(ToolInput press, StrokeBuffer buffer)
    {
        var replacement = press.Secondary ? Context.Secondary : Context.Primary;
        var target = Context.RecolorSampling == RecolorSampling.SecondaryColor
            ? (press.Secondary ? Context.Primary : Context.Secondary)
            : buffer.Original((int)press.X, (int)press.Y);
        var match = new ColorMatch(target, Context.Tolerance, Context.ToleranceAlpha);

        static byte Shift(byte value, byte from, byte to) => (byte)Math.Clamp(value + to - from, 0, 255);

        return (_, _, under, strength) =>
        {
            if (!match.Matches(under)) return under;
            // Full transparency has no color of its own: there is no difference to keep.
            var shifted = under.A == 0 || target.A == 0
                ? replacement
                : new Bgra(
                    Shift(under.B, target.B, replacement.B),
                    Shift(under.G, target.G, replacement.G),
                    Shift(under.R, target.R, replacement.R),
                    under.A);
            shifted = shifted with { A = Shift(under.A, target.A, replacement.A) };
            return PixelMath.Mix(under, shifted, strength);
        };
    }

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, StrokePoint from, StrokePoint to) =>
        Tip.Stroke(edit, buffer, Context, from, to);
}
