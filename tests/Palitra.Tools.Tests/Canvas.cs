using Palitra.Core;

namespace Palitra.Tools.Tests;

/// <summary>A surface plus the transactions a tool opened on it.</summary>
internal sealed class Canvas
{
    public static readonly Bgra Clear = default;
    public static readonly Bgra Black = new(0, 0, 0, 255);
    public static readonly Bgra White = new(255, 255, 255, 255);
    public static readonly Bgra Red = new(0, 0, 255, 255);

    public Canvas(int width = 20, int height = 10)
    {
        Surface = new Surface(width, height);
        Context = new ToolContext(new Document(width, height)) { Primary = Black, Secondary = Red };
    }

    public Surface Surface { get; }
    public ToolContext Context { get; }
    public List<FakeTransaction> Edits { get; } = [];
    public Func<int, int, byte> Selection { get; set; } = (_, _) => 255;

    public IEditTransaction Begin(string name)
    {
        var edit = new FakeTransaction(Surface);
        Edits.Add(edit);
        return edit;
    }

    public byte Coverage(int x, int y) => Selection(x, y);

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
}
