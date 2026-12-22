namespace Palitra.Core;

/// <summary>A canvas-sized shape to combine with the selection. 0 is unselected, 255 fully selected.</summary>
public sealed class SelectionMask(int width, int height)
{
    private readonly byte[] _coverage = new byte[checked(width * height)];

    public int Width { get; } = width;
    public int Height { get; } = height;

    public byte this[int x, int y]
    {
        get => _coverage[Index(x, y)];
        set => _coverage[Index(x, y)] = value;
    }

    private int Index(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)x, (uint)Width, nameof(x));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)y, (uint)Height, nameof(y));
        return y * Width + x;
    }
}

/// <summary>An empty selection means the whole canvas is editable.</summary>
public sealed class Selection
{
    internal Selection(SelectionData mask) => Mask = mask;

    /// <summary>Replaced as a whole, never changed in place.</summary>
    internal SelectionData Mask { get; set; }

    public bool IsEmpty => Mask.Bounds.IsEmpty;
    public RectI Bounds => Mask.Bounds;

    /// <summary>0 is unselected, 255 fully selected.</summary>
    public byte Coverage(int x, int y) => Mask.Coverage(x, y);
}

internal sealed class SelectionData
{
    public static readonly SelectionData None = new(null, 0, default);

    private readonly byte[]? _coverage;
    private readonly int _width;

    private SelectionData(byte[]? coverage, int width, RectI bounds)
    {
        _coverage = coverage;
        _width = width;
        Bounds = bounds;
    }

    public RectI Bounds { get; }

    public byte Coverage(int x, int y)
    {
        if (_coverage is null) return 255;
        bool inside = x >= Bounds.X && y >= Bounds.Y && x < Bounds.X + Bounds.Width && y < Bounds.Y + Bounds.Height;
        return inside ? _coverage[y * _width + x] : (byte)0;
    }

    /// <summary>
    /// Builds a canvas mask and finds its tight bounds. Rows are filled in parallel, so
    /// <paramref name="coverage"/> must only read.
    /// </summary>
    public static SelectionData Create(int width, int height, Func<int, int, byte> coverage)
    {
        var data = new byte[width * height];
        // First and last selected column of each row.
        var rows = new (int Left, int Right)[height];
        Parallel.For(0, height, y =>
        {
            int left = width, right = -1;
            for (int x = 0; x < width; x++)
            {
                byte value = coverage(x, y);
                if (value == 0) continue;
                data[y * width + x] = value;
                left = Math.Min(left, x);
                right = x;
            }
            rows[y] = (left, right);
        });

        int minX = width, maxX = -1, minY = height, maxY = -1;
        for (int y = 0; y < height; y++)
        {
            if (rows[y].Right < 0) continue;
            minX = Math.Min(minX, rows[y].Left);
            maxX = Math.Max(maxX, rows[y].Right);
            minY = Math.Min(minY, y);
            maxY = y;
        }
        return maxX < 0
            ? None
            : new SelectionData(data, width, new RectI(minX, minY, maxX - minX + 1, maxY - minY + 1));
    }

    public bool SameAs(SelectionData other) =>
        ReferenceEquals(this, other)
        || (Bounds == other.Bounds && _width == other._width
            && _coverage.AsSpan().SequenceEqual(other._coverage));
}
