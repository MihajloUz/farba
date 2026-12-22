using System.Text.Json;
using Palitra.Core;

namespace Palitra.IO;

public sealed record SaveOptions;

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
        Span<byte> start = stackalloc byte[8];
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

        if (!start.StartsWith(PngSignature))
            throw new ImageFormatException($"{name} is not an image format Palitra can open.");

        if (stream.Length > Array.MaxLength) throw new ImageFormatException($"{name} is too large to open.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var surface = Png.Decode(bytes) ?? throw new ImageFormatException(damaged);
        return new Document(surface.Width, surface.Height, [new Layer("Background", surface)]);
    }

    /// <summary>
    /// Saves in the format named by the extension and marks the document saved. Formats
    /// other than .palitra hold the flattened image.
    /// </summary>
    public static void Save(Document document, string path, SaveOptions options)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        switch (extension)
        {
            case ".palitra":
                AtomicFile.Write(path, stream => NativeFormat.Write(document, stream));
                break;
            case ".png":
                var flat = Flatten(document);
                AtomicFile.Write(path, stream => stream.Write(Png.Encode(flat)));
                break;
            default:
                throw new ImageFormatException(
                    $"Palitra cannot save {(extension.Length > 0 ? extension : "files without an extension")}. "
                    + "Use .png or .palitra.");
        }
        document.MarkSaved();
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
}
