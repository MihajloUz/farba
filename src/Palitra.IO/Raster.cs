using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Palitra.Core;
using SkiaSharp;

namespace Palitra.IO;

/// <summary>Single-layer pixel formats: PNG, JPEG, WebP and BMP.</summary>
internal static class Raster
{
    public static byte[] EncodePng(Surface surface) =>
        Encode(surface, pixels => pixels.Encode(SKEncodedImageFormat.Png, 100));

    public static byte[] EncodeJpeg(Surface surface, int quality) =>
        Encode(surface, pixels => pixels.Encode(SKEncodedImageFormat.Jpeg, quality));

    public static byte[] EncodeWebp(Surface surface, int quality, bool lossless)
    {
        // For lossless WebP the number is compression effort, not picture quality.
        var options = lossless
            ? new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 75)
            : new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, quality);
        return Encode(surface, pixels => pixels.Encode(options));
    }

    /// <summary>24-bit, bottom row first. Skia cannot write BMP.</summary>
    public static void WriteBmp(Surface surface, Stream stream)
    {
        const int headerSize = 54;
        int rowSize = (surface.Width * 3 + 3) & ~3;
        long fileSize = headerSize + (long)rowSize * surface.Height;

        Span<byte> header = stackalloc byte[headerSize];
        header.Clear();
        "BM"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header[2..], checked((uint)fileSize));
        BinaryPrimitives.WriteInt32LittleEndian(header[10..], headerSize);
        BinaryPrimitives.WriteInt32LittleEndian(header[14..], 40);
        BinaryPrimitives.WriteInt32LittleEndian(header[18..], surface.Width);
        BinaryPrimitives.WriteInt32LittleEndian(header[22..], surface.Height);
        BinaryPrimitives.WriteInt16LittleEndian(header[26..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(header[28..], 24);
        stream.Write(header);

        var row = new byte[rowSize];
        for (int y = surface.Height - 1; y >= 0; y--)
        {
            var pixels = surface.Row(y);
            for (int x = 0; x < pixels.Length; x++)
                (row[x * 3], row[x * 3 + 1], row[x * 3 + 2]) = (pixels[x].B, pixels[x].G, pixels[x].R);
            stream.Write(row);
        }
    }

    /// <summary>
    /// Returns null if the data is damaged, cut short or too large. The size in the header
    /// is checked before pixel memory is allocated.
    /// </summary>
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
        return Upright(surface, codec.EncodedOrigin);
    }

    /// <summary>Turns or mirrors a photo the way its camera orientation tag asks.</summary>
    private static Surface Upright(Surface source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft) return source;

        int w = source.Width, h = source.Height;
        bool sideways = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = sideways ? new Surface(h, w) : new Surface(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var (toX, toY) = origin switch
                {
                    SKEncodedOrigin.TopRight => (w - 1 - x, y),
                    SKEncodedOrigin.BottomRight => (w - 1 - x, h - 1 - y),
                    SKEncodedOrigin.BottomLeft => (x, h - 1 - y),
                    SKEncodedOrigin.LeftTop => (y, x),
                    SKEncodedOrigin.RightTop => (h - 1 - y, x),
                    SKEncodedOrigin.RightBottom => (h - 1 - y, w - 1 - x),
                    SKEncodedOrigin.LeftBottom => (y, w - 1 - x),
                    _ => (x, y),
                };
                result[toX, toY] = source[x, y];
            }
        return result;
    }

    private static byte[] Encode(Surface surface, Func<SKPixmap, SKData?> encode)
    {
        using var bitmap = new SKBitmap(Info(surface.Width, surface.Height));
        var bytes = bitmap.GetPixelSpan();
        for (int y = 0; y < surface.Height; y++)
            MemoryMarshal.AsBytes(surface.Row(y)).CopyTo(bytes[(y * bitmap.RowBytes)..]);

        using var pixels = bitmap.PeekPixels();
        using var data = encode(pixels)
            ?? throw new ImageFormatException("The image could not be encoded. It may be too large for this format.");
        return data.ToArray();
    }

    // Straight alpha and no color space, so stored values are read and written unchanged.
    private static SKImageInfo Info(int width, int height) =>
        new(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
}
