using Palitra.Core;

namespace Palitra.App;

/// <summary>A straight piece of the selection border, in image pixels.</summary>
public readonly record struct Edge(int X1, int Y1, int X2, int Y2);

/// <summary>Traces the border between selected and unselected pixels.</summary>
public static class Outline
{
    public static List<Edge> Of(Selection selection)
    {
        var edges = new List<Edge>();
        if (selection.IsEmpty) return edges;
        var b = selection.Bounds;
        bool Inside(int x, int y) =>
            x >= b.X && y >= b.Y && x < b.X + b.Width && y < b.Y + b.Height && selection.Coverage(x, y) >= 128;

        // Neighbouring unit edges on one line are joined into a single segment.
        for (var y = b.Y; y <= b.Y + b.Height; y++)
            for (int x = b.X, start = -1; x <= b.X + b.Width; x++)
            {
                var border = Inside(x, y - 1) != Inside(x, y);
                if (border && start < 0) start = x;
                if (!border && start >= 0)
                {
                    edges.Add(new Edge(start, y, x, y));
                    start = -1;
                }
            }
        for (var x = b.X; x <= b.X + b.Width; x++)
            for (int y = b.Y, start = -1; y <= b.Y + b.Height; y++)
            {
                var border = Inside(x - 1, y) != Inside(x, y);
                if (border && start < 0) start = y;
                if (!border && start >= 0)
                {
                    edges.Add(new Edge(x, start, x, y));
                    start = -1;
                }
            }
        return edges;
    }
}
