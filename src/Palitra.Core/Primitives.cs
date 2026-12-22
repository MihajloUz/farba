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
    private Bgra[] _pixels;

    public Surface(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _pixels = new Bgra[checked(width * height)];
    }

    public int Width { get; private set; }
    public int Height { get; private set; }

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

    internal void Flip(FlipAxis axis)
    {
        if (axis == FlipAxis.Horizontal)
            for (int y = 0; y < Height; y++) Row(y).Reverse();
        else
            for (int y = 0; y < Height / 2; y++)
            {
                var top = Row(y);
                var bottom = Row(Height - 1 - y);
                for (int x = 0; x < Width; x++) (top[x], bottom[x]) = (bottom[x], top[x]);
            }
    }

    /// <summary>Turns in place, so history entries keep pointing at the same surface.</summary>
    internal void Rotate(Rotation rotation)
    {
        if (rotation == Rotation.Half)
        {
            _pixels.AsSpan().Reverse();
            return;
        }

        var turned = new Bgra[_pixels.Length];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int newX = rotation == Rotation.Clockwise90 ? Height - 1 - y : y;
                int newY = rotation == Rotation.Clockwise90 ? x : Width - 1 - x;
                turned[newY * Height + newX] = _pixels[y * Width + x];
            }
        _pixels = turned;
        (Width, Height) = (Height, Width);
    }

    public Surface Clone()
    {
        var copy = new Surface(Width, Height);
        _pixels.CopyTo(copy._pixels, 0);
        return copy;
    }
}
