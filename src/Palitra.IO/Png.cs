using System.Runtime.InteropServices;
using Palitra.Core;
using SkiaSharp;

namespace Palitra.IO;

internal static class Png
{
    public static byte[] Encode(Surface surface)
    {
        using var bitmap = new SKBitmap(Info(surface.Width, surface.Height));
        var bytes = bitmap.GetPixelSpan();
        for (int y = 0; y < surface.Height; y++)
            MemoryMarshal.AsBytes(surface.Row(y)).CopyTo(bytes[(y * bitmap.RowBytes)..]);

        using var pixels = bitmap.PeekPixels();
        using var data = pixels.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new ImageFormatException("The image could not be encoded as PNG.");
        return data.ToArray();
    }

    /// <summary>Returns null if the data is damaged, cut short or too large.</summary>
    public static Surface? Decode(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null || !Document.IsValidSize(codec.Info.Width, codec.Info.Height)) return null;

        using var bitmap = new SKBitmap(Info(codec.Info.Width, codec.Info.Height));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) return null;

        var surface = new Surface(bitmap.Width, bitmap.Height);
        var source = bitmap.GetPixelSpan();
        for (int y = 0; y < surface.Height; y++)
        {
            var row = MemoryMarshal.AsBytes(surface.Row(y));
            source.Slice(y * bitmap.RowBytes, row.Length).CopyTo(row);
        }
        return surface;
    }

    // Straight alpha and no color space, so stored values are read and written unchanged.
    private static SKImageInfo Info(int width, int height) =>
        new(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
}
