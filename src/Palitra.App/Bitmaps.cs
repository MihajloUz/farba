using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Palitra.Core;
using SkiaSharp;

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

    public static Surface ToSurface(Bitmap bitmap)
    {
        // Going through PNG gives straight alpha in BGRA order whatever the source format is.
        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        using var codec = SKCodec.Create(stream);
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var decoded = SKBitmap.Decode(codec, info);
        var surface = new Surface(info.Width, info.Height);
        var bytes = decoded.GetPixelSpan();
        for (var y = 0; y < info.Height; y++)
            bytes.Slice(y * decoded.RowBytes, info.Width * 4).CopyTo(MemoryMarshal.AsBytes(surface.Row(y)));
        return surface;
    }
}
