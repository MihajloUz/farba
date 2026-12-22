using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using Palitra.Core;

namespace Palitra.IO;

/// <summary>A zip holding manifest.json and one PNG per layer, bottom layer first.</summary>
internal static class NativeFormat
{
    private const int Version = 1;
    private const int MaxLayers = 1000;
    private const long MaxLayerPixels = 1_000_000_000;
    private const int MaxManifestBytes = 4 * 1024 * 1024;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true,
    };

    private sealed record Manifest(int Version, int Width, int Height, int ActiveLayer, LayerEntry?[]? Layers);

    private sealed record LayerEntry(string? Name, bool Visible, byte Opacity, BlendMode BlendMode, string? File);

    /// <summary>What can be saved is exactly what can be opened.</summary>
    internal static void CheckLimits(int width, int height, int layers)
    {
        long pixels = (long)width * height;
        if (!Document.IsValidSize(width, height))
            throw new ImageFormatException(
                $"The image is {width} x {height} pixels. Make the image smaller: each side can be "
                + $"{Document.MaxDimension} pixels and {Document.MaxPixels / 1_000_000} megapixels in total.");
        if (layers > MaxLayers)
            throw new ImageFormatException(
                $"The image has {layers} layers and a .palitra file holds {MaxLayers}. Merge or delete layers.");
        if (pixels * layers > MaxLayerPixels)
            throw new ImageFormatException(
                $"The layers hold too many pixels: {pixels * layers / 1_000_000} megapixels, and a .palitra file "
                + $"holds {MaxLayerPixels / 1_000_000}. Merge or delete layers, or make the image smaller.");
    }

    /// <summary>Checks the limits now and returns the writer, so a refusal touches no file.</summary>
    public static Action<Stream> PrepareWrite(Document document)
    {
        CheckLimits(document.Width, document.Height, document.Layers.Count);
        var layers = document.Layers
            .Select((l, i) => new LayerEntry(l.Name, l.Visible, l.Opacity, l.BlendMode, $"layers/{i}.png"))
            .ToArray();
        var manifest = JsonSerializer.SerializeToUtf8Bytes(
            new Manifest(Version, document.Width, document.Height, document.ActiveLayerIndex, layers), Json);
        if (manifest.Length > MaxManifestBytes)
            throw new ImageFormatException("The layer names are too long to save. Shorten the layer names.");

        return stream =>
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
            for (int i = 0; i < layers.Length; i++)
            {
                // PNG data is already compressed.
                using var entry = zip.CreateEntry(layers[i]!.File!, CompressionLevel.NoCompression).Open();
                entry.Write(Raster.EncodePng(document.Layers[i].Surface));
            }

            using var last = zip.CreateEntry("manifest.json").Open();
            last.Write(manifest);
        };
    }

    public static Document Read(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var manifest = JsonSerializer.Deserialize<Manifest>(Bytes(zip, "manifest.json", MaxManifestBytes), Json)
            ?? throw Damaged();

        if (manifest.Version > Version)
            throw new ImageFormatException("This file was made by a newer version of Palitra.");
        var (width, height) = (manifest.Width, manifest.Height);
        if (manifest.Version != Version || width <= 0 || height <= 0
            || manifest.Layers is not { Length: > 0 } entries
            || manifest.ActiveLayer < 0 || manifest.ActiveLayer >= entries.Length)
            throw Damaged();
        CheckLimits(width, height, entries.Length);

        long largestPng = (long)width * height * 8 + (1 << 20);
        var layers = entries.Select(entry =>
        {
            if (entry is not { Name: not null, File: not null } || !Enum.IsDefined(entry.BlendMode))
                throw Damaged();
            var surface = Raster.Decode(Bytes(zip, entry.File, largestPng));
            if (surface is null || surface.Width != width || surface.Height != height) throw Damaged();
            return new Layer(entry.Name, surface)
            {
                Visible = entry.Visible,
                Opacity = entry.Opacity,
                BlendMode = entry.BlendMode,
            };
        }).ToList();

        return new Document(width, height, layers) { ActiveLayerIndex = manifest.ActiveLayer };
    }

    /// <summary>
    /// Reads one entry, refusing sizes no real file would have. Memory grows with the data
    /// actually present, not with the length the zip claims.
    /// </summary>
    private static byte[] Bytes(ZipArchive zip, string name, long limit)
    {
        var entry = zip.GetEntry(name) ?? throw Damaged();
        limit = Math.Min(limit, Array.MaxLength);
        using var stream = entry.Open();
        using var bytes = new MemoryStream();
        var buffer = new byte[81920];
        for (int read; (read = stream.Read(buffer)) > 0;)
        {
            if (bytes.Length + read > limit) throw Damaged();
            bytes.Write(buffer, 0, read);
        }
        return bytes.ToArray();
    }

    private static InvalidDataException Damaged() => new("Damaged Palitra file.");
}
