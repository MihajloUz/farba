namespace Palitra.Core;

/// <summary>
/// One tile's pixels that are not currently on the layer: the old ones while the edit
/// is applied, the new ones while it is undone.
/// </summary>
internal sealed class Tile(RectI area, Bgra[] stored)
{
    public const int Size = 64;

    private Bgra[] _stored = stored;

    public RectI Area { get; } = area;

    /// <summary>Exchanges the stored pixels with those on the surface.</summary>
    public void Swap(Surface surface)
    {
        var current = Read(surface, Area);
        Write(surface);
        _stored = current;
    }

    public void Write(Surface surface)
    {
        for (int y = 0; y < Area.Height; y++)
            _stored.AsSpan(y * Area.Width, Area.Width).CopyTo(surface.Row(Area.Y + y)[Area.X..]);
    }

    public static Bgra[] Read(Surface surface, RectI area)
    {
        var pixels = new Bgra[area.Width * area.Height];
        for (int y = 0; y < area.Height; y++)
            surface.Row(area.Y + y).Slice(area.X, area.Width).CopyTo(pixels.AsSpan(y * area.Width));
        return pixels;
    }
}

internal sealed class EditTransaction(Document document, Layer layer, string name) : IEditTransaction
{
    private readonly Dictionary<(int, int), Tile> _tiles = [];
    private readonly SelectionData _selection = document.Selection.Mask;
    private bool _ended;

    private readonly Surface _target = layer.Surface;

    public Surface Target
    {
        get
        {
            ThrowIfEnded();
            return _target;
        }
    }

    public void Touch(RectI area)
    {
        ThrowIfEnded();
        area = area.Intersect(document.CanvasBounds);
        if (area.IsEmpty) return;

        for (int ty = area.Y / Tile.Size; ty <= (area.Y + area.Height - 1) / Tile.Size; ty++)
            for (int tx = area.X / Tile.Size; tx <= (area.X + area.Width - 1) / Tile.Size; tx++)
            {
                if (_tiles.ContainsKey((tx, ty))) continue;
                var tileArea = new RectI(tx * Tile.Size, ty * Tile.Size, Tile.Size, Tile.Size)
                    .Intersect(document.CanvasBounds);
                _tiles.Add((tx, ty), new Tile(tileArea, Tile.Read(_target, tileArea)));
            }

        document.Invalidate(area);
    }

    public void Commit()
    {
        if (_ended) return;
        End();
        var selection = document.Selection.Mask;
        bool selectionChanged = !selection.SameAs(_selection);
        if (_tiles.Count == 0 && !selectionChanged)
        {
            document.History.RaiseChanged();
            return;
        }

        Tile[] tiles = [.. _tiles.Values];
        foreach (var tile in tiles) document.Invalidate(tile.Area);
        document.History.Push(new PixelEntry(name, layer, tiles, _selection, selection));
    }

    public void Dispose()
    {
        if (_ended) return;
        End();
        document.SetMask(_selection);
        foreach (var tile in _tiles.Values)
        {
            tile.Write(_target);
            document.Invalidate(tile.Area);
        }
        document.History.RaiseChanged();
    }

    private void ThrowIfEnded()
    {
        if (_ended) throw new InvalidOperationException("This edit was already committed or cancelled.");
    }

    private void End()
    {
        _ended = true;
        document.EditEnded(this);
    }
}

internal sealed class PixelEntry(
    string name, Layer layer, Tile[] tiles, SelectionData selectionBefore, SelectionData selectionAfter) : IHistoryEntry
{
    public string Name => name;

    public void Undo(Document document) => Apply(document, selectionBefore);
    public void Redo(Document document) => Apply(document, selectionAfter);

    private void Apply(Document document, SelectionData selection)
    {
        if (!selectionBefore.SameAs(selectionAfter)) document.SetMask(selection);
        foreach (var tile in tiles)
        {
            tile.Swap(layer.Surface);
            document.Invalidate(tile.Area);
        }
    }
}
