using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>One pixel wide, no antialiasing.</summary>
public sealed class PencilTool(ToolContext context) : StrokeTool(context)
{
    public override string Id => "pencil";
    private protected override string EntryName => "Pencil";

    private protected override PixelPaint Paint(ToolInput press, StrokeBuffer buffer)
    {
        var paint = ColorPaint.For(Context, press.Secondary);
        return (_, _, under, strength) => paint(under, strength);
    }

    private protected override void Segment(
        IEditTransaction edit, StrokeBuffer buffer, StrokePoint from, StrokePoint to)
    {
        // Bresenham's line: steps pixel by pixel from one end to the other using integers.
        int x = (int)Math.Floor(from.X), y = (int)Math.Floor(from.Y);
        int endX = (int)Math.Floor(to.X), endY = (int)Math.Floor(to.Y);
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
