using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Palitra.Core;

namespace Palitra.App;

internal static class Bitmaps
{
    public static WriteableBitmap Create(int width, int height) => new(
        new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);

    /// <summary>Copies a block of <paramref name="source"/> starting at x, y into the whole bitmap.</summary>
    public static void Write(WriteableBitmap bitmap, Surface source, int x, int y)
    {
        using var buffer = bitmap.Lock();
        for (var row = 0; row < buffer.Size.Height; row++)
        {
            var pixels = MemoryMarshal.AsBytes(source.Row(y + row).Slice(x, buffer.Size.Width));
            unsafe
            {
                var target = new Span<byte>((byte*)buffer.Address + row * buffer.RowBytes, pixels.Length);
                pixels.CopyTo(target);
            }
        }
    }

    public static WriteableBitmap FromSurface(Surface surface)
    {
        var bitmap = Create(surface.Width, surface.Height);
        Write(bitmap, surface, 0, 0);
        return bitmap;
    }

    public static unsafe Surface ToSurface(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        var surface = new Surface(size.Width, size.Height);
        using var copy = Create(size.Width, size.Height);
        using var buffer = copy.Lock();
        bitmap.CopyPixels(buffer, AlphaFormat.Unpremul);
        for (var y = 0; y < size.Height; y++)
        {
            var source = new Span<byte>((byte*)buffer.Address + y * buffer.RowBytes, size.Width * 4);
            source.CopyTo(MemoryMarshal.AsBytes(surface.Row(y)));
        }
        return surface;
    }
}
