namespace Palitra.Core;

public sealed partial class Document
{
    /// <summary>Adds a transparent layer above the active one and makes it active.</summary>
    public void AddLayer(string? name = null) =>
        InsertLayer(new Layer(name ?? $"Layer {_layers.Count + 1}", new Surface(Width, Height)), "Add layer");

    /// <summary>Puts a document-sized layer above the active one and makes it active.</summary>
    public void InsertLayer(Layer layer, string entryName = "Insert layer")
    {
        if (layer.Surface.Width != Width || layer.Surface.Height != Height)
            throw new ArgumentException("The layer must be the size of the document.", nameof(layer));
        ChangeStructure(entryName, () =>
        {
            _layers.Insert(ActiveLayerIndex + 1, layer);
            ActiveLayerIndex++;
        });
    }

    public void DeleteLayer(int index)
    {
        CheckLayer(index);
        if (_layers.Count == 1) throw new InvalidOperationException("The only layer cannot be deleted.");
        ChangeStructure("Delete layer", () =>
        {
            int active = ActiveLayerIndex > index ? ActiveLayerIndex - 1 : ActiveLayerIndex;
            _activeLayer = 0;
            _layers.RemoveAt(index);
            ActiveLayerIndex = Math.Min(active, _layers.Count - 1);
        });
    }

    public void DuplicateLayer(int index)
    {
        CheckLayer(index);
        CancelPendingEdit();
        var source = _layers[index];
        var copy = new Layer(source.Name, source.Surface.Clone())
        {
            Visible = source.Visible,
            Opacity = source.Opacity,
            BlendMode = source.BlendMode,
        };
        ChangeStructure("Duplicate layer", () =>
        {
            _layers.Insert(index + 1, copy);
            ActiveLayerIndex = index + 1;
        });
    }

    /// <summary>Moves a layer to another position, counted from the bottom, and makes it active.</summary>
    public void MoveLayer(int from, int to)
    {
        CheckLayer(from);
        CheckLayer(to);
        if (from == to) return;
        ChangeStructure("Move layer", () =>
        {
            var layer = _layers[from];
            _layers.RemoveAt(from);
            _layers.Insert(to, layer);
            ActiveLayerIndex = to;
        });
    }

    /// <summary>Blends a layer into the one below, which keeps its own properties.</summary>
    public void MergeLayerDown(int index)
    {
        CheckLayer(index);
        if (index == 0) throw new InvalidOperationException("There is no layer below to merge into.");
        CancelPendingEdit();

        var upper = _layers[index];
        var lower = _layers[index - 1];
        var merged = lower.Surface.Clone();
        if (upper.Visible)
            for (int y = 0; y < Height; y++)
                Blending.BlendRow(merged.Row(y), upper.Surface.Row(y), upper.BlendMode, upper.Opacity);

        ChangeStructure("Merge layer down", () =>
        {
            _activeLayer = 0;
            _layers.RemoveAt(index);
            lower.Surface = merged;
            ActiveLayerIndex = index - 1;
        });
    }

    /// <summary>Replaces all layers with one holding what is visible.</summary>
    public void Flatten()
    {
        if (_layers.Count == 1) return;
        CancelPendingEdit();
        var flat = new Surface(Width, Height);
        Compositor.Render(this, CanvasBounds, flat);
        ChangeStructure("Flatten", () =>
        {
            _activeLayer = 0;
            _layers.Clear();
            _layers.Add(new Layer("Background", flat));
        });
    }

    public void SetLayerProperties(int index, string name, bool visible, byte opacity, BlendMode blendMode)
    {
        CheckLayer(index);
        CancelPendingEdit();
        var layer = _layers[index];
        var before = new LayerProperties(layer.Name, layer.Visible, layer.Opacity, layer.BlendMode);
        var after = new LayerProperties(name, visible, opacity, blendMode);
        if (before == after) return;

        var entry = new LayerPropertiesEntry(layer, before, after);
        entry.Redo(this);
        History.Push(entry);
    }

    public void FlipLayer(int index, bool horizontal)
    {
        CheckLayer(index);
        CancelPendingEdit();
        var layer = _layers[index];
        Reversible("Flip layer", Flip, Flip);

        void Flip(Document _) => layer.Surface.Flip(horizontal);
    }

    private void CheckLayer(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _layers.Count);
    }
}

internal readonly record struct LayerProperties(string Name, bool Visible, byte Opacity, BlendMode BlendMode);

internal sealed class LayerPropertiesEntry(Layer layer, LayerProperties before, LayerProperties after) : IHistoryEntry
{
    public string Name => "Layer properties";
    public void Undo(Document document) => Apply(document, before);
    public void Redo(Document document) => Apply(document, after);

    private void Apply(Document document, LayerProperties p)
    {
        (layer.Name, layer.Visible, layer.Opacity, layer.BlendMode) = (p.Name, p.Visible, p.Opacity, p.BlendMode);
        document.Invalidate(document.CanvasBounds);
    }
}
