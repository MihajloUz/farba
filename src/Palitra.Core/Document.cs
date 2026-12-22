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

public interface IHistoryEntry
{
    string Name { get; }
    void Undo(Document document);
    void Redo(Document document);
}

/// <summary>Disposing without <see cref="Commit"/> restores the pixels.</summary>
public interface IEditTransaction : IDisposable
{
    Surface Target { get; }
    /// <summary>Call before writing to an area so its old pixels can be kept.</summary>
    void Touch(RectI area);
    void Commit();
}

public sealed partial class Document
{
    private readonly List<Layer> _layers;
    private EditTransaction? _pending;

    public Document(int width, int height)
        : this(width, height, [new Layer("Background", new Surface(width, height))])
    {
    }

    /// <summary>Builds a document from existing layers, for example when loading a file.</summary>
    public Document(int width, int height, IEnumerable<Layer> layers)
    {
        _layers = [.. layers];
        if (_layers.Count == 0)
            throw new ArgumentException("A document needs at least one layer.", nameof(layers));
        if (_layers.Any(l => l.Surface.Width != width || l.Surface.Height != height))
            throw new ArgumentException("Every layer must be the size of the document.", nameof(layers));
        Width = width;
        Height = height;
        History = new History(this);
    }

    public int Width { get; internal set; }
    public int Height { get; internal set; }
    public IReadOnlyList<Layer> Layers => _layers;
    private int _activeLayer;

    public int ActiveLayerIndex
    {
        get => _activeLayer;
        set
        {
            CheckLayer(value);
            _activeLayer = value;
        }
    }
    public Selection Selection { get; } = new(SelectionData.None);
    public History History { get; }
    public bool IsDirty => History.IsDirty;

    /// <summary>
    /// Pixels in this area changed or are about to. It can be raised before the write,
    /// so listeners should mark the area and redraw later.
    /// </summary>
    public event Action<RectI>? Invalidated;

    /// <summary>Call after the document has been written to disk.</summary>
    public void MarkSaved() => History.MarkSaved();

    /// <summary>Edits the active layer. An unfinished earlier edit is cancelled.</summary>
    public IEditTransaction BeginEdit(string name)
    {
        CancelPendingEdit();
        var edit = _pending = new EditTransaction(this, _layers[ActiveLayerIndex], name);
        History.RaiseChanged();
        return edit;
    }

    internal bool HasPendingEdit => _pending is not null;

    internal bool CancelPendingEdit()
    {
        if (_pending is null) return false;
        _pending.Dispose();
        return true;
    }

    internal void EditEnded(EditTransaction edit)
    {
        if (_pending == edit) _pending = null;
    }

    internal RectI CanvasBounds => new(0, 0, Width, Height);
    internal void Invalidate(RectI area) => Invalidated?.Invoke(area);
}
