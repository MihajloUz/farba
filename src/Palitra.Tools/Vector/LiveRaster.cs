using Palitra.Core;
using Palitra.Tools.Drawing;
using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>One thing to draw: its shape as coverage, and how that coverage paints.</summary>
/// <param name="Bounds">Image area the drawing cannot leave.</param>
/// <param name="Solid">The color that full coverage leaves whatever was underneath, if there is one.</param>
/// <param name="Draw">Draws in image coordinates on a canvas that records coverage.</param>
internal readonly record struct RasterLayer(
    SKRect Bounds, Action<SKCanvas> Draw, Func<Bgra, float, Bgra> Paint, Bgra? Solid = null);

/// <summary>
/// An open edit that can be redrawn any number of times, always from the pixels as they were.
/// Only the tiles a drawing covers are written, so a thin outline around a large area is cheap.
/// </summary>
internal sealed class LiveRaster : IDisposable
{
    private const int Size = 64;

    /// <summary>Coverage of one layer, canvas-sized and reused between redraws.</summary>
    private sealed class Mask : IDisposable
    {
        public readonly SKBitmap Bitmap;
        public readonly SKCanvas Canvas;
        public HashSet<int> Tiles = [];
        private readonly nint _pixels;
        private readonly int _stride, _width;

        public Mask(int width, int height)
        {
            Bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Alpha8, SKAlphaType.Premul));
            Bitmap.Erase(SKColors.Transparent);
            Canvas = new SKCanvas(Bitmap);
            // Asked once: each call crosses into native code, and rows are read very often.
            (_pixels, _stride, _width) = (Bitmap.GetPixels(), Bitmap.RowBytes, width);
        }

        public unsafe Span<byte> Row(int y) => new((byte*)_pixels + (long)y * _stride, _width);

        public void Dispose()
        {
            Canvas.Dispose();
            Bitmap.Dispose();
        }
    }

    private readonly Document _document;
    private readonly string _name;
    private IEditTransaction? _edit;
    private Surface? _original;
    private readonly List<Mask> _masks = [];
    private HashSet<int> _painted = [];
    private int _columns;

    /// <summary>The edit itself begins with the first drawing.</summary>
    public LiveRaster(Document document, string name)
    {
        (_document, _name) = (document, name);
    }

    public bool IsDrawing => _edit is not null;

    /// <summary>
    /// Allocates the buffers ahead of the first drawing, which is slow on a large canvas. No
    /// edit begins, so the document can still change until then.
    /// </summary>
    public void Prepare()
    {
        _original = _document.Layers[_document.ActiveLayerIndex].Surface.Clone();
        _masks.Add(new Mask(_document.Width, _document.Height));
    }

    private IEditTransaction Begin()
    {
        var edit = _document.BeginEdit(_name);
        var target = edit.Target;
        _columns = (target.Width + Size - 1) / Size;
        // Buffers made ahead of time are no use if the image has been resized since.
        if (_original is not null && (_original.Width != target.Width || _original.Height != target.Height))
        {
            _original = null;
            foreach (var mask in _masks) mask.Dispose();
            _masks.Clear();
        }
        if (_original is null) _original = target.Clone();
        else
            for (int y = 0; y < target.Height; y++) target.Row(y).CopyTo(_original.Row(y));
        return edit;
    }

    public void Draw(params ReadOnlySpan<RasterLayer> layers)
    {
        _edit ??= Begin();
        while (_masks.Count < layers.Length) _masks.Add(new Mask(_document.Width, _document.Height));

        var painted = new HashSet<int>();
        for (int i = 0; i < _masks.Count; i++)
        {
            var mask = _masks[i];
            Parallel.ForEach(mask.Tiles, tile => Clear(mask, tile));
            mask.Tiles = [];
            if (i >= layers.Length) continue;
            layers[i].Draw(mask.Canvas);
            mask.Canvas.Flush();
            mask.Tiles = Covered(mask, layers[i].Bounds);
            painted.UnionWith(mask.Tiles);
        }

        // Tiles drawn last time must go back, tiles drawn now must be painted.
        var changed = new HashSet<int>(painted);
        changed.UnionWith(_painted);
        _painted = painted;
        Touch(changed);

        var drawn = layers.ToArray();
        var selection = _document.Selection;
        Parallel.ForEach(changed, tile => Compose(tile, drawn, selection));
    }

    /// <summary>Adds a history step, unless no pixel ended up different.</summary>
    public void Commit()
    {
        if (_painted.Any(Differs)) _edit!.Commit();
    }

    private bool Differs(int tile)
    {
        var area = AreaOf(tile);
        for (int y = area.Y; y < area.Y + area.Height; y++)
            if (!_edit!.Target.Row(y).Slice(area.X, area.Width)
                    .SequenceEqual(_original!.Row(y).Slice(area.X, area.Width)))
                return true;
        return false;
    }

    public void Dispose()
    {
        _edit?.Dispose();
        foreach (var mask in _masks) mask.Dispose();
    }

    private RectI AreaOf(int tile) =>
        new RectI(tile % _columns * Size, tile / _columns * Size, Size, Size)
            .Intersect(new RectI(0, 0, _document.Width, _document.Height));

    private void Clear(Mask mask, int tile)
    {
        var area = AreaOf(tile);
        for (int y = area.Y; y < area.Y + area.Height; y++) mask.Row(y).Slice(area.X, area.Width).Clear();
    }

    private HashSet<int> Covered(Mask mask, SKRect bounds)
    {
        // Two spare pixels for antialiasing and rounding.
        int left = (int)Math.Clamp(Math.Floor(bounds.Left) - 2, 0, _document.Width);
        int top = (int)Math.Clamp(Math.Floor(bounds.Top) - 2, 0, _document.Height);
        int right = (int)Math.Clamp(Math.Ceiling(bounds.Right) + 2, 0, _document.Width);
        int bottom = (int)Math.Clamp(Math.Ceiling(bounds.Bottom) + 2, 0, _document.Height);
        var found = new System.Collections.Concurrent.ConcurrentBag<int>();
        Parallel.For(top / Size, (bottom + Size - 1) / Size, ty =>
        {
            for (int tx = left / Size; tx * Size < right; tx++)
            {
                var area = AreaOf(ty * _columns + tx);
                for (int y = area.Y; y < area.Y + area.Height; y++)
                    if (mask.Row(y).Slice(area.X, area.Width).ContainsAnyExcept((byte)0))
                    {
                        found.Add(ty * _columns + tx);
                        break;
                    }
            }
        });
        return [.. found];
    }

    /// <summary>Announces the tiles about to change, joining neighbors in a row.</summary>
    private void Touch(HashSet<int> tiles)
    {
        RectI run = default;
        foreach (int tile in tiles.Order())
        {
            var area = AreaOf(tile);
            if (!run.IsEmpty && run.Y == area.Y && run.X + run.Width == area.X)
            {
                run = run.Union(area);
                continue;
            }
            if (!run.IsEmpty) _edit!.Touch(run);
            run = area;
        }
        if (!run.IsEmpty) _edit!.Touch(run);
    }

    private void Compose(int tile, RasterLayer[] layers, Selection selection)
    {
        var area = AreaOf(tile);
        var target = _edit!.Target;
        bool whole = selection.IsEmpty;
        for (int y = area.Y; y < area.Y + area.Height; y++)
        {
            var row = target.Row(y).Slice(area.X, area.Width);
            _original!.Row(y).Slice(area.X, area.Width).CopyTo(row);
            for (int i = 0; i < layers.Length; i++)
            {
                if (!_masks[i].Tiles.Contains(tile)) continue;
                var coverage = _masks[i].Row(y).Slice(area.X, area.Width);
                // Inside a filled shape whole runs are one block write.
                if (whole && layers[i].Solid is { } solid && !coverage.ContainsAnyExcept((byte)255))
                {
                    row.Fill(solid);
                    continue;
                }
                // Neighbors are often identical, so the last blend is reused.
                Bgra under = default, result = default;
                int last = -1;
                for (int x = 0; x < row.Length; x++)
                {
                    if (coverage[x] == 0) continue;
                    int value = whole ? coverage[x] : (coverage[x] * selection.Coverage(area.X + x, y) + 127) / 255;
                    if (value == 0) continue;
                    if (value != last || row[x] != under)
                    {
                        (under, last) = (row[x], value);
                        result = layers[i].Paint(under, value / 255f);
                    }
                    row[x] = result;
                }
            }
        }
    }
}
