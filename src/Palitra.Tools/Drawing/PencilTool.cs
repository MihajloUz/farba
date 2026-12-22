using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>One pixel wide, no antialiasing.</summary>
public sealed class PencilTool(
    ToolContext context,
    Func<string, IEditTransaction>? begin = null,
    Func<int, int, byte>? coverage = null) : StrokeTool(context, begin, coverage)
{
    public override string Id => "pencil";
    private protected override string EntryName => "Pencil";

    private protected override Func<Bgra, float, Bgra> Paint(bool secondary)
    {
        var color = secondary ? Context.Secondary : Context.Primary;
        return (under, strength) => PixelMath.Over(under, color, strength);
    }

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, double x0, double y0, double x1, double y1)
    {
        // Bresenham's line: steps pixel by pixel from one end to the other using integers.
        int x = (int)Math.Floor(x0), y = (int)Math.Floor(y0);
        int endX = (int)Math.Floor(x1), endY = (int)Math.Floor(y1);
        int dx = Math.Abs(endX - x), dy = -Math.Abs(endY - y);
        int stepX = x < endX ? 1 : -1, stepY = y < endY ? 1 : -1;
        int error = dx + dy;
        ReadOnlySpan<byte> full = [255];
        while (true)
        {
            if (x >= 0 && y >= 0 && x < edit.Target.Width && y < edit.Target.Height)
            {
                edit.Touch(new RectI(x, y, 1, 1));
                buffer.PaintRow(x, y, full);
            }
            if (x == endX && y == endY) return;
            int doubled = 2 * error;
            if (doubled >= dy) { error += dy; x += stepX; }
            if (doubled <= dx) { error += dx; y += stepY; }
        }
    }
}
