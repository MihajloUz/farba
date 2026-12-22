namespace Palitra.Core;

public enum BlendMode
{
    Normal, Multiply, Additive, ColorBurn, ColorDodge, Reflect, Glow,
    Overlay, Difference, Negation, Lighten, Darken, Screen, Xor,
}

public sealed class Layer(string name, Surface surface)
{
    public string Name { get; set; } = name;
    public bool Visible { get; set; } = true;
    public byte Opacity { get; set; } = 255;
    public BlendMode BlendMode { get; set; }
    public Surface Surface { get; internal set; } = surface;
}

/// <summary>An empty selection means the whole canvas is editable.</summary>
public sealed class Selection
{
    public bool IsEmpty => Bounds.IsEmpty;
    public RectI Bounds { get; internal set; }
    public byte Coverage(int x, int y) =>
        IsEmpty ? (byte)255 : throw new NotImplementedException("Plan task 2");
}

public interface IHistoryEntry
{
    string Name { get; }
    void Undo(Document document);
    void Redo(Document document);
}

public sealed class History
{
    public IReadOnlyList<IHistoryEntry> Entries { get; } = new List<IHistoryEntry>();
    public void Undo() => throw new NotImplementedException("Plan task 2");
    public void Redo() => throw new NotImplementedException("Plan task 2");
}

/// <summary>Disposing without <see cref="Commit"/> restores the pixels.</summary>
public interface IEditTransaction : IDisposable
{
    Surface Target { get; }
    /// <summary>Call before writing to an area so its old pixels can be kept.</summary>
    void Touch(RectI area);
    void Commit();
}

public sealed class Document
{
    private readonly List<Layer> _layers;

    public Document(int width, int height)
    {
        Width = width;
        Height = height;
        _layers = [new Layer("Background", new Surface(width, height))];
    }

    public int Width { get; internal set; }
    public int Height { get; internal set; }
    public IReadOnlyList<Layer> Layers => _layers;
    public int ActiveLayerIndex { get; set; }
    public Selection Selection { get; } = new();
    public History History { get; } = new();
    public bool IsDirty { get; internal set; }
    public event Action<RectI>? Invalidated;

    public IEditTransaction BeginEdit(string name) => throw new NotImplementedException("Plan task 2");
    internal void Invalidate(RectI area) => Invalidated?.Invoke(area);
}

public static class Compositor
{
    public static void Render(Document document, RectI area, Surface target) =>
        throw new NotImplementedException("Plan task 2");
}
