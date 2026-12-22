using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Palitra.Core;

namespace Palitra.App;

public enum ImageOp
{
    Undo, Redo, AddLayer, DeleteLayer, DuplicateLayer, MergeDown, FlipLayerHorizontal, FlipLayerVertical,
    RotateLayer180, ImportLayer, Crop, FlipHorizontal, FlipVertical, RotateClockwise, RotateCounterClockwise,
    Rotate180, Flatten, SelectAll, Deselect, InvertSelection,
}

public readonly record struct LayerProperties(string Name, bool Visible, byte Opacity, BlendMode BlendMode);

/// <summary>Every call into Core, IO and Tools that is not merged yet goes through here.</summary>
public interface IImageOps
{
    bool IsDirty(Document d);
    void Render(Document d, RectI area, Surface target);
    Document Load(string path);
    /// <summary>Writes the file and marks the document clean.</summary>
    void Save(Document d, string path);
    void Apply(Document d, ImageOp op);
    void Resize(Document d, int width, int height);
    void CanvasSize(Document d, int width, int height);
    Surface Copy(Document d, bool merged);
    void Paste(Document d, Surface pixels, bool newLayer);
    void Erase(Document d, Bgra replacement);
    void Fill(Document d, Bgra color);
    void SetLayer(Document d, int index, LayerProperties properties);
    void MoveLayer(Document d, int from, int to);
    ITool? CreateTool(string id, ToolContext context);
    /// <summary>History entries from this index on are undone.</summary>
    int HistoryPosition(Document d) => d.History.Entries.Count;
}

/// <summary>
/// Stand-in until the Core, IO and Tools branches are merged. It can show and copy a document.
/// Anything that would change or store one reports that it is not available.
/// </summary>
public sealed class StubImageOps : IImageOps
{
    private static NotSupportedException Missing(string what) =>
        new($"{what} is not available in this build yet.");

    public bool IsDirty(Document d) => d.IsDirty;

    public void Render(Document d, RectI area, Surface target)
    {
        var source = d.Layers[0].Surface;
        for (var y = 0; y < area.Height; y++)
            source.Row(area.Y + y).Slice(area.X, area.Width).CopyTo(target.Row(y));
    }

    public Document Load(string path) => throw Missing("Opening files");
    public void Save(Document d, string path) => throw Missing("Saving");
    public void Apply(Document d, ImageOp op) => throw Missing("This command");
    public void Resize(Document d, int width, int height) => throw Missing("Resize");
    public void CanvasSize(Document d, int width, int height) => throw Missing("Canvas size");

    public Surface Copy(Document d, bool merged)
    {
        var copy = new Surface(d.Width, d.Height);
        Render(d, new RectI(0, 0, d.Width, d.Height), copy);
        return copy;
    }

    public void Paste(Document d, Surface pixels, bool newLayer) => throw Missing("Pasting into a layer");
    public void Erase(Document d, Bgra replacement) => throw Missing("Erasing");
    public void Fill(Document d, Bgra color) => throw Missing("Filling");
    public void SetLayer(Document d, int index, LayerProperties properties) => throw Missing("Layer properties");
    public void MoveLayer(Document d, int from, int to) => throw Missing("Moving layers");
    public ITool? CreateTool(string id, ToolContext context) => null;
}

public interface IImageClipboard
{
    Task Set(Surface pixels);
    Task<Surface?> Get();
}

public sealed class SystemClipboard(Func<IClipboard?> clipboard) : IImageClipboard
{
    public async Task Set(Surface pixels)
    {
        // The clipboard can read the bitmap later, so it is not disposed here.
        if (clipboard() is { } c) await c.SetBitmapAsync(Bitmaps.FromSurface(pixels));
    }

    public async Task<Surface?> Get()
    {
        if (clipboard() is not { } c) return null;
        using var bitmap = await c.TryGetBitmapAsync();
        return bitmap is null ? null : Bitmaps.ToSurface(bitmap);
    }
}
