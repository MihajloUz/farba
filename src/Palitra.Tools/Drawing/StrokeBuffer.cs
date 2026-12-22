using Palitra.Core;

namespace Palitra.Tools.Drawing;

/// <summary>The new value of the pixel at (x, y), given its value before the stroke.</summary>
internal delegate Bgra PixelPaint(int x, int y, Bgra under, float strength);

/// <summary>
/// Keeps, for the pixels one stroke has reached, their value before the stroke and the
/// strongest coverage so far. Each pixel is recomputed from its original, so overlapping
/// segments do not build up.
/// </summary>
internal sealed class StrokeBuffer(Surface target, Func<int, int, byte> selection)
{
    private const int Size = 64;

    private sealed class Tile
    {
        public readonly Bgra[] Original = new Bgra[Size * Size];
        public readonly byte[] Coverage = new byte[Size * Size];
    }

    private readonly Dictionary<(int, int), Tile> _tiles = [];

    /// <summary>How this stroke changes a pixel. Set before the first row is painted.</summary>
    public PixelPaint Paint { private get; set; } = (_, _, under, _) => under;

    /// <summary>Whether any pixel now differs from what it was.</summary>
    public bool Changed()
    {
        foreach (var ((tx, ty), tile) in _tiles)
        {
            int left = tx * Size, top = ty * Size;
            int width = Math.Min(Size, target.Width - left), height = Math.Min(Size, target.Height - top);
            for (int y = 0; y < height; y++)
                if (!target.Row(top + y).Slice(left, width).SequenceEqual(tile.Original.AsSpan(y * Size, width)))
                    return true;
        }
        return false;
    }

    /// <summary>A pixel as it was before the stroke.</summary>
    public Bgra Original(int x, int y) =>
        _tiles.TryGetValue((x / Size, y / Size), out var tile)
            ? tile.Original[y % Size * Size + x % Size]
            : target[x, y];

    /// <summary>Applies coverage for the pixels starting at (x, y). The run must be on the canvas.</summary>
    public void PaintRow(int x, int y, ReadOnlySpan<byte> coverage)
    {
        var row = target.Row(y);
        Tile? tile = null;
        int tileX = -1;
        for (int i = 0; i < coverage.Length; i++, x++)
        {
            byte value = coverage[i];
            if (value == 0) continue;
            if (x / Size != tileX)
            {
                tileX = x / Size;
                tile = TileAt(tileX, y / Size);
            }
            int at = y % Size * Size + x % Size;
            if (value <= tile!.Coverage[at]) continue;
            tile.Coverage[at] = value;
            float strength = value / 255f * (selection(x, y) / 255f);
            row[x] = Paint(x, y, tile.Original[at], strength);
        }
    }

    private Tile TileAt(int tx, int ty)
    {
        if (_tiles.TryGetValue((tx, ty), out var tile)) return tile;
        tile = new Tile();
        int left = tx * Size, top = ty * Size;
        int width = Math.Min(Size, target.Width - left), height = Math.Min(Size, target.Height - top);
        for (int y = 0; y < height; y++)
            target.Row(top + y).Slice(left, width).CopyTo(tile.Original.AsSpan(y * Size));
        _tiles.Add((tx, ty), tile);
        return tile;
    }
}
