using System.Text.Json;
using Farba.Core;

namespace Farba.IO;

public sealed record SaveOptions
{
    private readonly int _quality = 95;

    /// <summary>1 to 100, for JPEG and lossy WebP.</summary>
    public int Quality
    {
        get => _quality;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);
            _quality = value;
        }
    }

    /// <summary>
    /// Writes WebP without losing anything visible. The color stored in fully transparent
    /// pixels is dropped, because SkiaSharp offers no option to keep it.
    /// </summary>
    public bool Lossless { get; init; }
}

/// <summary>What a save kept. Anything but <see cref="Complete"/> leaves the document unsaved.</summary>
public enum SaveResult
{
    Complete,
    /// <summary>The file holds the flattened picture, without the layers or their settings.</summary>
    LayersLost,
    /// <summary>Transparent parts were put on white, because the format has no transparency.</summary>
    TransparencyLost,
}

public static class ImageFile
{
    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> ZipSignature => [(byte)'P', (byte)'K', 3, 4];

    /// <summary>
    /// Opens an image, judging its type by content. Throws <see cref="ImageFormatException"/>
    /// for unreadable content; file system errors stay <see cref="IOException"/>.
    /// </summary>
    public static Document Load(string path)
    {
        var name = Path.GetFileName(path);
        using var stream = File.OpenRead(path);
        Span<byte> start = stackalloc byte[12];
        start = start[..stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false)];
        stream.Position = 0;

        var damaged = $"{name} is damaged or incomplete and cannot be opened.";
        if (start.StartsWith(ZipSignature))
        {
            try
            {
                return NativeFormat.Read(stream);
            }
            catch (Exception e) when (e is InvalidDataException or JsonException or EndOfStreamException or NotSupportedException)
            {
                throw new ImageFormatException(damaged, e);
            }
            catch (ImageFormatException e)
            {
                throw new ImageFormatException($"{name} cannot be opened. {e.Message}", e);
            }
        }

        if (!IsRaster(start))
            throw new ImageFormatException($"{name} is not an image format Farba can open.");

        if (stream.Length > Array.MaxLength) throw new ImageFormatException($"{name} is too large to open.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var surface = Raster.Decode(bytes) ?? throw new ImageFormatException(damaged);
        return new Document(surface.Width, surface.Height, [new Layer("Background", surface)]);
    }

    /// <summary>
    /// Whether files with this extension keep their layers. The app was called Palitra up to
    /// version 1.1, and pictures saved with that name must still open and save.
    /// </summary>
    public static bool IsLayered(string extension) => extension is ".farba" or ".palitra";

    /// <summary>
    /// Saves in the format named by the extension. Formats other than .farba hold the
    /// flattened image. Marks the document saved only when the result is
    /// <see cref="SaveResult.Complete"/>; JPEG and WebP compression loss does not count.
    /// </summary>
    public static SaveResult Save(Document document, string path, SaveOptions options)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        // Every format is held to what Load accepts.
        NativeFormat.CheckLimits(document.Width, document.Height, layers: 1);
        bool transparencyLost = false;
        Surface Opaque()
        {
            var flat = Flatten(document);
            transparencyLost = HasTransparency(flat);
            return OnWhite(flat);
        }

        Action<Stream> write = extension switch
        {
            _ when IsLayered(extension) => NativeFormat.PrepareWrite(document),
            ".png" => stream => stream.Write(Raster.EncodePng(Flatten(document))),
            ".jpg" or ".jpeg" => stream => stream.Write(Raster.EncodeJpeg(Opaque(), options.Quality)),
            ".bmp" => stream => Raster.WriteBmp(Opaque(), stream),
            ".webp" => stream => stream.Write(Raster.EncodeWebp(Flatten(document), options.Quality, options.Lossless)),
            _ => throw new ImageFormatException(
                $"Farba cannot save {(extension.Length > 0 ? extension + " files" : "a file without an extension")}. "
                + "Use .farba, .png, .jpg, .bmp or .webp."),
        };
        AtomicFile.Write(path, write);

        bool keepsLayers = IsLayered(extension)
            || document.Layers is [{ Visible: true, Opacity: 255, BlendMode: BlendMode.Normal }];
        var result = !keepsLayers ? SaveResult.LayersLost
            : transparencyLost ? SaveResult.TransparencyLost
            : SaveResult.Complete;
        if (result == SaveResult.Complete) document.MarkSaved();
        return result;
    }

    private static Surface Flatten(Document document)
    {
        // A lone opaque layer is written as it is. Compositing would drop the color
        // stored in fully transparent pixels.
        if (document.Layers is [{ Visible: true, Opacity: 255 } only]) return only.Surface;

        var flat = new Surface(document.Width, document.Height);
        Compositor.Render(document, new RectI(0, 0, document.Width, document.Height), flat);
        return flat;
    }

    private static bool IsRaster(ReadOnlySpan<byte> start) =>
        start.StartsWith(PngSignature)
        || start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])
        || start.StartsWith("BM"u8)
        || (start.Length >= 12 && start.StartsWith("RIFF"u8) && start[8..].StartsWith("WEBP"u8));

    private static bool HasTransparency(Surface surface)
    {
        for (int y = 0; y < surface.Height; y++)
            foreach (var pixel in surface.Row(y))
                if (pixel.A != 255) return true;
        return false;
    }

    /// <summary>For formats without transparency.</summary>
    private static Surface OnWhite(Surface flat)
    {
        var result = new Surface(flat.Width, flat.Height);
        var white = new Bgra(255, 255, 255, 255);
        for (int y = 0; y < flat.Height; y++)
        {
            var from = flat.Row(y);
            var to = result.Row(y);
            for (int x = 0; x < to.Length; x++) to[x] = Blending.Blend(white, from[x], BlendMode.Normal, 255);
        }
        return result;
    }
}
