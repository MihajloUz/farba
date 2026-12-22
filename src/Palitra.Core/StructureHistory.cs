namespace Palitra.Core;

/// <summary>Size, layer list and selection at one moment. Surfaces are referenced, not copied.</summary>
internal sealed record DocumentState(
    int Width, int Height, (Layer Layer, Surface Surface)[] Layers, int ActiveLayer, SelectionMask Selection);

public sealed partial class Document
{
    /// <summary>Records a change to the layer list or to whole surfaces.</summary>
    private void ChangeStructure(string name, Action change)
    {
        CancelPendingEdit();
        var before = Capture();
        change();
        History.Push(new StructureEntry(name, before, Capture()));
        Invalidate(CanvasBounds);
    }

    /// <summary>Records a change that can be reversed by computation, so no pixels are stored.</summary>
    private void Reversible(string name, Action<Document> apply, Action<Document> reverse)
    {
        CancelPendingEdit();
        var entry = new ReversibleEntry(name, apply, reverse, Selection.Mask);
        entry.Redo(this);
        History.Push(entry);
    }

    private DocumentState Capture() => new(
        Width, Height, [.. _layers.Select(l => (l, l.Surface))], ActiveLayerIndex, Selection.Mask);

    internal void Restore(DocumentState state)
    {
        Width = state.Width;
        Height = state.Height;
        _layers.Clear();
        foreach (var (layer, surface) in state.Layers)
        {
            layer.Surface = surface;
            _layers.Add(layer);
        }
        _activeLayer = state.ActiveLayer;
        SetMask(state.Selection);
        Invalidate(CanvasBounds);
    }
}

internal sealed class StructureEntry(string name, DocumentState before, DocumentState after) : IHistoryEntry
{
    public string Name => name;
    public void Undo(Document document) => document.Restore(before);
    public void Redo(Document document) => document.Restore(after);
}

internal sealed class ReversibleEntry(
    string name, Action<Document> apply, Action<Document> reverse, SelectionMask selection) : IHistoryEntry
{
    public string Name => name;

    public void Undo(Document document)
    {
        reverse(document);
        document.SetMask(selection);
        document.Invalidate(document.CanvasBounds);
    }

    public void Redo(Document document)
    {
        apply(document);
        document.SetMask(SelectionMask.None);
        document.Invalidate(document.CanvasBounds);
    }
}
