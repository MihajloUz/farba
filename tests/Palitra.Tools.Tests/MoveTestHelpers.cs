using Palitra.Core;

namespace Palitra.Tools.Tests;

internal static class MoveHelpers
{
    public static ToolInput At(double x, double y, bool shift = false, bool alt = false, bool ctrl = false, bool secondary = false) =>
        new(x, y, secondary, ctrl, shift, alt, 1);

    public static void Drag(this ITool tool, (double X, double Y) from, (double X, double Y) to,
        bool shift = false, bool alt = false, bool ctrl = false, bool secondary = false)
    {
        tool.PointerDown(At(from.X, from.Y, shift, alt, ctrl, secondary));
        tool.PointerMove(At((from.X + to.X) / 2, (from.Y + to.Y) / 2, shift, alt, ctrl, secondary));
        tool.PointerMove(At(to.X, to.Y, shift, alt, ctrl, secondary));
        tool.PointerUp(At(to.X, to.Y, shift, alt, ctrl, secondary));
    }

    public static void SelectBox(this Document d, int x, int y, int width, int height)
    {
        var mask = new SelectionMask(d.Width, d.Height);
        for (int py = y; py < y + height; py++)
            for (int px = x; px < x + width; px++)
                mask[px, py] = 255;
        d.Select(mask, CombineMode.Replace);
    }

    public static Bgra[] Snapshot(Surface s)
    {
        var all = new Bgra[s.Width * s.Height];
        for (int y = 0; y < s.Height; y++) s.Row(y).CopyTo(all.AsSpan(y * s.Width));
        return all;
    }
}
