using Avalonia;
using Avalonia.Input;
using Palitra.Core;

namespace Palitra.App;

/// <summary>Picks the mouse pointer for the move tools, using the same zones as their hit testing.</summary>
internal static class Pointers
{
    private const double Handle = 6, RotateMargin = 24;
    private static readonly Dictionary<CanvasPointer, Cursor> Cache = [];

    /// <param name="box">The overlay's four corners in view coordinates, clockwise from the top left.</param>
    public static CanvasPointer At(Point mouse, IReadOnlyList<Point> box, Point pivot)
    {
        var across = box[1] - box[0];
        var down = box[3] - box[0];
        double width = Length(across), height = Length(down);
        if (width <= 0 || height <= 0) return CanvasPointer.Move;
        var centre = (box[0] + box[2]) / 2;
        var from = mouse - centre;
        // The mouse in the box's own, unturned coordinates.
        double x = (from.X * across.X + from.Y * across.Y) / width, y = (from.X * down.X + from.Y * down.Y) / height;
        double outX = Math.Abs(x) - width / 2, outY = Math.Abs(y) - height / 2;
        var inside = outX <= 0 && outY <= 0;
        var reach = inside ? Math.Min(Handle, Math.Min(width, height) / 6) : Handle;
        bool Near(Point p) => Math.Abs(p.X - mouse.X) <= reach && Math.Abs(p.Y - mouse.Y) <= reach;

        if (Near(pivot)) return CanvasPointer.Pivot;
        (int X, int Y)[] sides = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
        foreach (var (sx, sy) in sides)
        {
            var handle = centre + across / 2 * sx + down / 2 * sy;
            if (Near(handle)) return Towards(handle - centre);
        }
        return !inside && Math.Max(outX, outY) <= RotateMargin ? CanvasPointer.Rotate : CanvasPointer.Move;
    }

    private static double Length(Point p) => Math.Sqrt(p.X * p.X + p.Y * p.Y);

    /// <summary>The resize pointer for a handle in this direction, which follows the box's rotation.</summary>
    private static CanvasPointer Towards(Point direction)
    {
        CanvasPointer[] around =
        [
            CanvasPointer.ScaleRight, CanvasPointer.ScaleBottomRight, CanvasPointer.ScaleBottom,
            CanvasPointer.ScaleBottomLeft, CanvasPointer.ScaleLeft, CanvasPointer.ScaleTopLeft,
            CanvasPointer.ScaleTop, CanvasPointer.ScaleTopRight,
        ];
        var eighth = (int)Math.Round(Math.Atan2(direction.Y, direction.X) / (Math.PI / 4));
        return around[(eighth + 8) % 8];
    }

    public static Cursor Cursor(CanvasPointer pointer)
    {
        if (!Cache.TryGetValue(pointer, out var cursor))
            Cache[pointer] = cursor = pointer switch
            {
                CanvasPointer.Move => new Cursor(StandardCursorType.SizeAll),
                CanvasPointer.Rotate => RotateCursor(),
                CanvasPointer.Pivot => new Cursor(StandardCursorType.Hand),
                CanvasPointer.ScaleLeft => new Cursor(StandardCursorType.LeftSide),
                CanvasPointer.ScaleRight => new Cursor(StandardCursorType.RightSide),
                CanvasPointer.ScaleTop => new Cursor(StandardCursorType.TopSide),
                CanvasPointer.ScaleBottom => new Cursor(StandardCursorType.BottomSide),
                CanvasPointer.ScaleTopLeft => new Cursor(StandardCursorType.TopLeftCorner),
                CanvasPointer.ScaleTopRight => new Cursor(StandardCursorType.TopRightCorner),
                CanvasPointer.ScaleBottomLeft => new Cursor(StandardCursorType.BottomLeftCorner),
                CanvasPointer.ScaleBottomRight => new Cursor(StandardCursorType.BottomRightCorner),
                _ => Avalonia.Input.Cursor.Default,
            };
        return cursor;
    }

    /// <summary>There is no standard rotation pointer, so this draws an open ring with an arrow head.</summary>
    private static Cursor RotateCursor()
    {
        const int size = 24;
        var picture = new Surface(size, size);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                double dx = x - 11.5, dy = y - 11.5, radius = Math.Sqrt(dx * dx + dy * dy);
                var angle = Math.Atan2(dy, dx) * 180 / Math.PI;
                var ring = angle is < -80 or > -10;
                // The head points down onto the right end of the opening.
                var head = y is >= 5 and <= 10 && Math.Abs(x - 18.5) <= (10 - y) * .9;
                if ((ring && Math.Abs(radius - 7) <= 1) || head) picture[x, y] = new Bgra(0, 0, 0, 255);
                else if ((ring && Math.Abs(radius - 7) <= 2.2) || (y is >= 4 and <= 11 && Math.Abs(x - 18.5) <= (11 - y) * .9 + 1))
                    picture[x, y] = new Bgra(255, 255, 255, 255);
            }
        return new Cursor(Bitmaps.FromSurface(picture), new PixelPoint(12, 12));
    }
}
