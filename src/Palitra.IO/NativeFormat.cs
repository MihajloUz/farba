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

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true,
    };

    private sealed record Manifest(int Version, int Width, int Height, int ActiveLayer, LayerEntry?[]? Layers);

    private sealed record LayerEntry(string? Name, bool Visible, byte Opacity, BlendMode BlendMode, string? File);

    public static void Write(Document document, Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        var layers = new LayerEntry[document.Layers.Count];
        for (int i = 0; i < layers.Length; i++)
        {
            var layer = document.Layers[i];
            var file = $"layers/{i}.png";
            layers[i] = new LayerEntry(layer.Name, layer.Visible, layer.Opacity, layer.BlendMode, file);
            // PNG data is already compressed.
            using var entry = zip.CreateEntry(file, CompressionLevel.NoCompression).Open();
            entry.Write(Raster.EncodePng(layer.Surface));
        }

        using var manifest = zip.CreateEntry("manifest.json").Open();
        JsonSerializer.Serialize(
            manifest,
            new Manifest(Version, document.Width, document.Height, document.ActiveLayerIndex, layers),
            Json);
    }

    public static Document Read(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var manifest = JsonSerializer.Deserialize<Manifest>(Bytes(zip, "manifest.json", 1 << 22), Json)
            ?? throw Damaged();

        if (manifest.Version > Version)
            throw new ImageFormatException("This file was made by a newer version of Palitra.");
        var (width, height) = (manifest.Width, manifest.Height);
        if (manifest.Version != Version || !Document.IsValidSize(width, height)
            || manifest.Layers is not { Length: > 0 and <= MaxLayers } entries
            || manifest.ActiveLayer < 0 || manifest.ActiveLayer >= entries.Length)
            throw Damaged();

        if ((long)width * height * entries.Length > MaxLayerPixels)
            throw new ImageFormatException("Its layers hold too many pixels in total.");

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
