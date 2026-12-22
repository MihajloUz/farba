using Palitra.Core;

namespace Palitra.Tools.Tests;

/// <summary>A real document with one transparent layer, and shortcuts for the tests.</summary>
internal sealed class Canvas
{
    public static readonly Bgra Clear = default;
    public static readonly Bgra Black = new(0, 0, 0, 255);
    public static readonly Bgra White = new(255, 255, 255, 255);
    public static readonly Bgra Red = new(0, 0, 255, 255);

    private int _selectionEntries;

    public Canvas(int width = 20, int height = 10)
    {
        Document = new Document(width, height);
        Context = new ToolContext(Document) { Primary = Black, Secondary = Red };
    }

    public Document Document { get; }
    public ToolContext Context { get; }
    public Surface Surface => Document.Layers[0].Surface;

    /// <summary>History entries made by tools, leaving out the test's own selections.</summary>
    public int Edits => Document.History.Position - _selectionEntries;

    public void Select(Func<int, int, byte> coverage)
    {
        var mask = new SelectionMask(Document.Width, Document.Height);
        for (int y = 0; y < Document.Height; y++)
            for (int x = 0; x < Document.Width; x++)
                mask[x, y] = coverage(x, y);
        Document.Select(mask, CombineMode.Replace);
        _selectionEntries++;
    }

    public static ToolInput At(double x, double y, bool secondary = false, bool ctrl = false, bool shift = false) =>
        new(x, y, secondary, ctrl, shift, false, 1);

    public static void Drag(ITool tool, double x0, double y0, double x1, double y1, bool secondary = false)
    {
        tool.PointerDown(At(x0, y0, secondary));
        tool.PointerMove(At(x1, y1, secondary));
        tool.PointerUp(At(x1, y1, secondary));
    }

    public int Count(Func<Bgra, bool> match)
    {
        int n = 0;
        for (int y = 0; y < Surface.Height; y++)
            foreach (var p in Surface.Row(y))
                if (match(p)) n++;
        return n;
    }

    public Bgra[] Pixels()
    {
        var all = new Bgra[Surface.Width * Surface.Height];
        for (int y = 0; y < Surface.Height; y++)
            Surface.Row(y).CopyTo(all.AsSpan(y * Surface.Width));
        return all;
    }
}
