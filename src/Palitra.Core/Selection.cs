namespace Palitra.Core;

public enum SelectionMode
{
    Replace, Add, Subtract, Intersect,
    /// <summary>Selects what is in exactly one of the old and new shapes.</summary>
    Invert,
}

/// <summary>An empty selection means the whole canvas is editable.</summary>
public sealed class Selection
{
    internal Selection(SelectionMask mask) => Mask = mask;

    /// <summary>Replaced as a whole, never changed in place.</summary>
    internal SelectionMask Mask { get; set; }

    public bool IsEmpty => Mask.Bounds.IsEmpty;
    public RectI Bounds => Mask.Bounds;

    /// <summary>0 is unselected, 255 fully selected.</summary>
    public byte Coverage(int x, int y) => Mask.Coverage(x, y);

    /// <summary>A copy that later changes to the document leave alone.</summary>
    public Selection Snapshot() => new(Mask);
}

internal sealed class SelectionMask
{
    public static readonly SelectionMask None = new(null, 0, default);

    private readonly byte[]? _coverage;
    private readonly int _width;

    private SelectionMask(byte[]? coverage, int width, RectI bounds)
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

    /// <summary>Builds a canvas mask and finds its tight bounds.</summary>
    public static SelectionMask Create(int width, int height, Func<int, int, byte> coverage)
    {
        var data = new byte[width * height];
        int left = width, top = height, right = -1, bottom = -1;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                byte value = coverage(x, y);
                if (value == 0) continue;
                data[y * width + x] = value;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = y;
            }
        return right < 0 ? None : new SelectionMask(data, width, new RectI(left, top, right - left + 1, bottom - top + 1));
    }

    public bool SameAs(SelectionMask other) =>
        ReferenceEquals(this, other)
        || (Bounds == other.Bounds && _width == other._width
            && _coverage.AsSpan().SequenceEqual(other._coverage));
}
