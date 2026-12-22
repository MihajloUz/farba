namespace Palitra.Core;

/// <summary>One pixel, straight (not premultiplied) alpha.</summary>
public readonly record struct Bgra(byte B, byte G, byte R, byte A);

public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public RectI Intersect(RectI o)
    {
        int x = Math.Max(X, o.X), y = Math.Max(Y, o.Y);
        int r = Math.Min(X + Width, o.X + o.Width), b = Math.Min(Y + Height, o.Y + o.Height);
        return r <= x || b <= y ? default : new RectI(x, y, r - x, b - y);
    }

    public RectI Union(RectI o)
    {
        if (IsEmpty) return o;
        if (o.IsEmpty) return this;
        int x = Math.Min(X, o.X), y = Math.Min(Y, o.Y);
        return new RectI(x, y, Math.Max(X + Width, o.X + o.Width) - x, Math.Max(Y + Height, o.Y + o.Height) - y);
    }
}

public sealed class Surface
{
    private readonly Bgra[] _pixels;

    public Surface(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _pixels = new Bgra[checked(width * height)];
    }

    public int Width { get; }
    public int Height { get; }

    public Bgra this[int x, int y]
    {
        get => Row(y)[x];
        set => Row(y)[x] = value;
    }

    public Span<Bgra> Row(int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        return _pixels.AsSpan(y * Width, Width);
    }

    public Surface Clone()
    {
        var copy = new Surface(Width, Height);
        _pixels.CopyTo(copy._pixels, 0);
        return copy;
    }
}
